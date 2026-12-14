using HomeServices.Api.Data;
using HomeServices.Api.Dtos;
using HomeServices.Api.Extensions;
using HomeServices.Api.Models;
using HomeServices.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HomeServices.Api.Controllers;

[ApiController]
[Route("api/bookings")]
[Authorize]
public class BookingsController(AppDbContext db) : ControllerBase
{
    private static readonly string[] SameDayTypes = { "Hourly", "PerSession", "PerVisit", "PerRequest" };

    private enum Actor { Customer, Provider, Either }

    // ---------------------------------------------------------------
    // Price quote: "Price per unit / Quantity / Estimated total" in the app
    // ---------------------------------------------------------------
    [HttpGet("quote")]
    [AllowAnonymous]
    public async Task<IActionResult> GetQuote(
        [FromQuery] int providerServiceId,
        [FromQuery] string bookingType,
        [FromQuery] int quantity = 1)
    {
        var unit = await (from p in db.ServicePrices
                          join s in db.ProviderServices on p.ProviderServiceId equals s.Id
                          where p.ProviderServiceId == providerServiceId
                                && p.BookingType == bookingType
                                && s.IsActive == true
                          select (decimal?)p.Price).FirstOrDefaultAsync();
        if (unit is null)
            return NotFound(new { message = "No price found for this service and booking type." });

        var (quote, error) = PriceCalculator.Calculate(bookingType, DateTime.UtcNow, quantity, unit.Value);
        if (error is not null)
            return BadRequest(new { message = error });

        return Ok(new { unitPrice = quote!.UnitPrice, quantity = quote.Quantity, total = quote.Total });
    }

    // ---------------------------------------------------------------
    // Create a booking (Customer): date + time + quantity, the end time is calculated
    // ---------------------------------------------------------------
    [HttpPost]
    [Authorize(Roles = "Customer")]
    public async Task<IActionResult> Create(CreateBookingDto dto)
    {
        var uid = User.GetUserId();
        var start = dto.StartDateTime;

        if (start < DateTime.UtcNow.AddDays(-1))
            return BadRequest(new { message = "Start date cannot be in the past." });

        var service = await db.ProviderServices.AsNoTracking()
            .FirstOrDefaultAsync(s => s.Id == dto.ProviderServiceId && s.IsActive == true);
        if (service is null)
            return NotFound(new { message = "Service not found." });

        var providerId = service.ProviderId;

        var provider = await (from p in db.ProviderProfiles
                              join u in db.Users on p.UserId equals u.Id
                              where p.UserId == providerId
                              select new { p.VerificationStatus, p.IsAvailable, UserActive = u.IsActive })
                             .FirstOrDefaultAsync();
        if (provider is null || provider.VerificationStatus != "Approved" || provider.UserActive != true)
            return BadRequest(new { message = "This provider is not available for booking." });
        if (provider.IsAvailable != true)
            return Conflict(new { message = "This provider is not accepting new requests right now." });

        var unit = await db.ServicePrices.AsNoTracking()
            .FirstOrDefaultAsync(p => p.ProviderServiceId == service.Id && p.BookingType == dto.BookingType);
        if (unit is null)
            return BadRequest(new { message = $"This service has no price for BookingType '{dto.BookingType}'." });

        var (quote, error) = PriceCalculator.Calculate(dto.BookingType, start, dto.Quantity, unit.Price);
        if (error is not null)
            return BadRequest(new { message = error });
        var end = quote!.End;

        // Short bookings must be inside the provider's working hours
        if (SameDayTypes.Contains(dto.BookingType))
        {
            if (start.Date != end.Date)
                return BadRequest(new { message = "This booking must start and end on the same day. Choose an earlier time or a smaller quantity." });

            var day = (byte)start.DayOfWeek;
            var startTime = TimeOnly.FromDateTime(start);
            var endTime = TimeOnly.FromDateTime(end);

            var fits = await db.Set<ProviderAvailability>().AnyAsync(a =>
                a.ProviderId == providerId
                && a.DayOfWeek == day
                && a.StartTime <= startTime
                && a.EndTime >= endTime);
            if (!fits)
                return Conflict(new { message = "The provider is not available at this time (outside working hours)." });
        }

        // The provider must not have an overlapping confirmed booking
        var busy = await db.Bookings.AnyAsync(b =>
            b.ProviderId == providerId
            && BookingStatuses.Blocking.Contains(b.Status)
            && b.StartDateTime < end
            && b.EndDateTime > start);
        if (busy)
            return Conflict(new { message = "The provider already has a booking in this period." });

        await using var tx = await db.Database.BeginTransactionAsync();

        var booking = new Booking
        {
            CustomerId = uid,
            ProviderId = providerId,
            ProviderServiceId = service.Id,
            BookingType = dto.BookingType,
            Quantity = dto.Quantity,
            StartDateTime = start,
            EndDateTime = end,
            Address = dto.Address.Trim(),
            Notes = dto.Notes,
            TotalPrice = quote.Total,
            Status = BookingStatuses.Pending
        };
        db.Bookings.Add(booking);
        await db.SaveChangesAsync();

        db.Set<BookingStatusHistory>().Add(new BookingStatusHistory
        {
            BookingId = booking.Id,
            Status = BookingStatuses.Pending,
            ChangedByUserId = uid,
            Note = "Booking created"
        });
        db.Notifications.Add(new Notification
        {
            UserId = providerId,
            Title = "New booking request",
            Message = $"You have a new booking request {BookingCodes.From(booking.Id)}.",
            Type = "BookingCreated"
        });
        await db.SaveChangesAsync();
        await tx.CommitAsync();

        var categoryName = await db.ServiceCategories
            .Where(c => c.Id == service.CategoryId)
            .Select(c => c.Name)
            .FirstOrDefaultAsync();

        // Everything the "Booking Confirmed" dialog needs
        return Ok(new
        {
            booking.Id,
            BookingCode = BookingCodes.From(booking.Id),
            booking.Status,
            ServiceTitle = service.Title,
            CategoryName = categoryName,
            booking.BookingType,
            booking.Quantity,
            UnitPrice = quote.UnitPrice,
            booking.StartDateTime,
            booking.EndDateTime,
            booking.TotalPrice
        });
    }

    // ---------------------------------------------------------------
    // My bookings (customer: his bookings, provider: his requests, admin: all)
    // ---------------------------------------------------------------
    [HttpGet]
    public async Task<IActionResult> List(
        [FromQuery] string? status,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20)
    {
        var uid = User.GetUserId();
        page = Math.Max(page, 1);
        pageSize = Math.Clamp(pageSize, 1, 50);

        var query = db.Bookings.AsNoTracking().AsQueryable();
        if (User.IsInRole("Customer")) query = query.Where(b => b.CustomerId == uid);
        else if (User.IsInRole("Provider")) query = query.Where(b => b.ProviderId == uid);

        if (!string.IsNullOrWhiteSpace(status))
            query = query.Where(b => b.Status == status);

        var total = await query.CountAsync();
        var items = await query
            .OrderByDescending(b => b.CreatedAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync();

        var userIds = items.Select(b => b.CustomerId).Concat(items.Select(b => b.ProviderId)).Distinct().ToList();
        var serviceIds = items.Select(b => b.ProviderServiceId).Distinct().ToList();
        var users = await db.Users.AsNoTracking()
            .Where(u => userIds.Contains(u.Id))
            .ToDictionaryAsync(u => u.Id, u => u.FullName);
        var services = await db.ProviderServices.AsNoTracking()
            .Where(s => serviceIds.Contains(s.Id))
            .ToDictionaryAsync(s => s.Id, s => new { s.Title, s.CategoryId });
        var categories = await db.ServiceCategories.AsNoTracking().ToDictionaryAsync(c => c.Id, c => c.Name);

        string? CategoryName(int serviceId)
        {
            var s = services.GetValueOrDefault(serviceId);
            return s is null ? null : categories.GetValueOrDefault(s.CategoryId);
        }

        return Ok(new
        {
            total,
            page,
            pageSize,
            items = items.Select(b => new
            {
                b.Id,
                BookingCode = BookingCodes.From(b.Id),
                b.Status,
                b.BookingType,
                b.Quantity,
                b.StartDateTime,
                b.EndDateTime,
                b.TotalPrice,
                b.Address,
                b.Notes,
                CategoryName = CategoryName(b.ProviderServiceId),
                ServiceTitle = services.GetValueOrDefault(b.ProviderServiceId)?.Title,
                CustomerName = users.GetValueOrDefault(b.CustomerId),
                ProviderName = users.GetValueOrDefault(b.ProviderId)
            })
        });
    }

    // ---------------------------------------------------------------
    // Booking details with status history
    // ---------------------------------------------------------------
    [HttpGet("{id:int}")]
    public async Task<IActionResult> GetById(int id)
    {
        var uid = User.GetUserId();
        var b = await db.Bookings.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id);
        if (b is null) return NotFound();
        if (!User.IsInRole("Admin") && b.CustomerId != uid && b.ProviderId != uid)
            return NotFound();

        var customerName = await db.Users.Where(u => u.Id == b.CustomerId).Select(u => u.FullName).FirstOrDefaultAsync();
        var providerName = await db.Users.Where(u => u.Id == b.ProviderId).Select(u => u.FullName).FirstOrDefaultAsync();
        var service = await db.ProviderServices.AsNoTracking().FirstOrDefaultAsync(s => s.Id == b.ProviderServiceId);
        var categoryName = service is null
            ? null
            : await db.ServiceCategories.Where(c => c.Id == service.CategoryId).Select(c => c.Name).FirstOrDefaultAsync();

        var history = await db.Set<BookingStatusHistory>().AsNoTracking()
            .Where(h => h.BookingId == id)
            .OrderBy(h => h.ChangedAt).ThenBy(h => h.Id)
            .Select(h => new { h.Status, h.Note, h.ChangedAt, h.ChangedByUserId })
            .ToListAsync();

        return Ok(new
        {
            b.Id,
            BookingCode = BookingCodes.From(b.Id),
            b.Status,
            b.BookingType,
            b.Quantity,
            b.StartDateTime,
            b.EndDateTime,
            b.Address,
            b.Notes,
            b.TotalPrice,
            b.CancellationReason,
            b.CreatedAt,
            b.CustomerId,
            CustomerName = customerName,
            b.ProviderId,
            ProviderName = providerName,
            b.ProviderServiceId,
            ServiceTitle = service?.Title,
            CategoryName = categoryName,
            History = history
        });
    }

    // ---------------------------------------------------------------
    // Status changes
    // Accept -> Confirmed (as in the app), then Mark as Completed.
    // ---------------------------------------------------------------
    [HttpPost("{id:int}/accept")]
    [Authorize(Roles = "Provider")]
    public Task<IActionResult> Accept(int id) =>
        Move(id, Actor.Provider, new[] { BookingStatuses.Pending }, BookingStatuses.Confirmed, null);

    [HttpPost("{id:int}/reject")]
    [Authorize(Roles = "Provider")]
    public Task<IActionResult> Reject(int id, ReasonDto dto) =>
        Move(id, Actor.Provider, new[] { BookingStatuses.Pending }, BookingStatuses.Cancelled, dto.Reason.Trim());

    // Optional step: the provider marks that the service has started
    [HttpPost("{id:int}/start")]
    [Authorize(Roles = "Provider")]
    public Task<IActionResult> Start(int id) =>
        Move(id, Actor.Provider,
            new[] { BookingStatuses.Accepted, BookingStatuses.Confirmed },
            BookingStatuses.InProgress, null);

    [HttpPost("{id:int}/complete")]
    [Authorize(Roles = "Provider")]
    public Task<IActionResult> Complete(int id) =>
        Move(id, Actor.Provider,
            new[] { BookingStatuses.Accepted, BookingStatuses.Confirmed, BookingStatuses.InProgress },
            BookingStatuses.Completed, null);

    [HttpPost("{id:int}/cancel")]
    [Authorize(Roles = "Customer,Provider")]
    public Task<IActionResult> Cancel(int id, ReasonDto dto) =>
        Move(id, Actor.Either,
            new[] { BookingStatuses.Pending, BookingStatuses.Accepted, BookingStatuses.Confirmed },
            BookingStatuses.Cancelled, dto.Reason.Trim());

    private async Task<IActionResult> Move(int id, Actor actor, string[] allowedFrom, string to, string? reason)
    {
        var uid = User.GetUserId();
        var booking = await db.Bookings.FirstOrDefaultAsync(b => b.Id == id);
        if (booking is null) return NotFound();

        var isCustomer = booking.CustomerId == uid;
        var isProvider = booking.ProviderId == uid;
        var allowed = actor switch
        {
            Actor.Customer => isCustomer,
            Actor.Provider => isProvider,
            _ => isCustomer || isProvider
        };
        if (!allowed) return NotFound();

        if (!allowedFrom.Contains(booking.Status))
            return Conflict(new { message = $"A booking in status '{booking.Status}' cannot move to '{to}'." });

        // Taking the provider's time must not create an overlap with another active booking
        if (BookingStatuses.Blocking.Contains(to) && !BookingStatuses.Blocking.Contains(booking.Status))
        {
            var clash = await db.Bookings.AnyAsync(b =>
                b.Id != id
                && b.ProviderId == booking.ProviderId
                && BookingStatuses.Blocking.Contains(b.Status)
                && b.StartDateTime < booking.EndDateTime
                && b.EndDateTime > booking.StartDateTime);
            if (clash)
                return Conflict(new { message = "You already have another booking in this period." });
        }

        booking.Status = to;
        booking.UpdatedAt = DateTime.UtcNow;
        if (to == BookingStatuses.Cancelled) booking.CancellationReason = reason;

        db.Set<BookingStatusHistory>().Add(new BookingStatusHistory
        {
            BookingId = id,
            Status = to,
            ChangedByUserId = uid,
            Note = reason
        });

        var (recipient, title, message) = BuildNotification(booking, to, isCustomer, reason);
        db.Notifications.Add(new Notification
        {
            UserId = recipient,
            Title = title,
            Message = message,
            Type = "Booking" + to
        });

        try
        {
            await db.SaveChangesAsync();
        }
        catch (DbUpdateException ex) when (ex.InnerException?.Message.Contains("overlapping booking") == true)
        {
            // Safety net: the database trigger blocked an overlap
            return Conflict(new { message = "The provider already has an overlapping booking in this period." });
        }

        return Ok(new { booking.Id, BookingCode = BookingCodes.From(booking.Id), booking.Status });
    }

    private static (int Recipient, string Title, string Message) BuildNotification(
        Booking b, string to, bool actorIsCustomer, string? reason)
    {
        var code = BookingCodes.From(b.Id);
        return to switch
        {
            BookingStatuses.Confirmed => (b.CustomerId, "Booking confirmed",
                $"Your booking {code} was accepted and confirmed by the provider."),
            BookingStatuses.InProgress => (b.CustomerId, "Service started",
                $"The service for booking {code} has started."),
            BookingStatuses.Completed => (b.CustomerId, "Service completed",
                $"Booking {code} is completed."),
            BookingStatuses.Cancelled when actorIsCustomer => (b.ProviderId, "Booking cancelled",
                $"The customer cancelled booking {code}: {reason}"),
            _ => (b.CustomerId, "Booking cancelled",
                $"The provider cancelled booking {code}: {reason}")
        };
    }
}
