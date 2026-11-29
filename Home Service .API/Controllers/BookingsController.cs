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
    // Create a booking (Customer)
    // ---------------------------------------------------------------
    [HttpPost]
    [Authorize(Roles = "Customer")]
    public async Task<IActionResult> Create(CreateBookingDto dto)
    {
        var uid = User.GetUserId();
        var start = dto.StartDateTime;
        var end = dto.EndDateTime;

        if (end <= start)
            return BadRequest(new { message = "End date/time must be after start." });
        if (start < DateTime.UtcNow.AddDays(-1))
            return BadRequest(new { message = "Start date cannot be in the past." });

        var service = await db.ProviderServices.AsNoTracking()
            .FirstOrDefaultAsync(s => s.Id == dto.ProviderServiceId && s.IsActive == true);
        if (service is null)
            return NotFound(new { message = "Service not found." });

        var providerId = service.ProviderId;

        // Only approved and active providers can be booked
        var providerOk = await (from p in db.ProviderProfiles
                                join u in db.Users on p.UserId equals u.Id
                                where p.UserId == providerId
                                      && p.VerificationStatus == "Approved"
                                      && u.IsActive == true
                                select p.UserId).AnyAsync();
        if (!providerOk)
            return BadRequest(new { message = "This provider is not available for booking." });

        // Price depends on the service and the booking type
        var unit = await db.ServicePrices.AsNoTracking()
            .FirstOrDefaultAsync(p => p.ProviderServiceId == service.Id && p.BookingType == dto.BookingType);
        if (unit is null)
            return BadRequest(new { message = $"This service has no price for BookingType '{dto.BookingType}'." });

        var (total, error) = PriceCalculator.Calculate(dto.BookingType, start, end, unit.Price);
        if (error is not null)
            return BadRequest(new { message = error });

        // Short bookings must be inside the provider's working hours
        if (SameDayTypes.Contains(dto.BookingType))
        {
            if (start.Date != end.Date)
                return BadRequest(new { message = "This booking type must start and end on the same day." });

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
            StartDateTime = start,
            EndDateTime = end,
            Address = dto.Address.Trim(),
            Notes = dto.Notes,
            TotalPrice = total!.Value,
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
            Message = $"You have a new booking request #{booking.Id}.",
            Type = "BookingCreated"
        });
        await db.SaveChangesAsync();
        await tx.CommitAsync();

        return Ok(new { booking.Id, booking.Status, booking.TotalPrice });
    }

    // ---------------------------------------------------------------
    // List my bookings (customer: his bookings, provider: his requests, admin: all)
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
        var titles = await db.ProviderServices.AsNoTracking()
            .Where(s => serviceIds.Contains(s.Id))
            .ToDictionaryAsync(s => s.Id, s => s.Title);

        return Ok(new
        {
            total,
            page,
            pageSize,
            items = items.Select(b => new
            {
                b.Id,
                b.Status,
                b.BookingType,
                b.StartDateTime,
                b.EndDateTime,
                b.TotalPrice,
                b.Address,
                CustomerName = users.GetValueOrDefault(b.CustomerId),
                ProviderName = users.GetValueOrDefault(b.ProviderId),
                ServiceTitle = titles.GetValueOrDefault(b.ProviderServiceId)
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
        var serviceTitle = await db.ProviderServices.Where(s => s.Id == b.ProviderServiceId).Select(s => s.Title).FirstOrDefaultAsync();

        var history = await db.Set<BookingStatusHistory>().AsNoTracking()
            .Where(h => h.BookingId == id)
            .OrderBy(h => h.ChangedAt).ThenBy(h => h.Id)
            .Select(h => new { h.Status, h.Note, h.ChangedAt, h.ChangedByUserId })
            .ToListAsync();

        return Ok(new
        {
            b.Id,
            b.Status,
            b.BookingType,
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
            ServiceTitle = serviceTitle,
            History = history
        });
    }

    // ---------------------------------------------------------------
    // Status changes
    // ---------------------------------------------------------------
    [HttpPost("{id:int}/accept")]
    [Authorize(Roles = "Provider")]
    public Task<IActionResult> Accept(int id) =>
        Move(id, Actor.Provider, new[] { BookingStatuses.Pending }, BookingStatuses.Accepted, null);

    [HttpPost("{id:int}/reject")]
    [Authorize(Roles = "Provider")]
    public Task<IActionResult> Reject(int id, ReasonDto dto) =>
        Move(id, Actor.Provider, new[] { BookingStatuses.Pending }, BookingStatuses.Cancelled, dto.Reason.Trim());

    [HttpPost("{id:int}/confirm")]
    [Authorize(Roles = "Customer")]
    public Task<IActionResult> Confirm(int id) =>
        Move(id, Actor.Customer, new[] { BookingStatuses.Accepted }, BookingStatuses.Confirmed, null);

    [HttpPost("{id:int}/start")]
    [Authorize(Roles = "Provider")]
    public Task<IActionResult> Start(int id) =>
        Move(id, Actor.Provider, new[] { BookingStatuses.Confirmed }, BookingStatuses.InProgress, null);

    [HttpPost("{id:int}/complete")]
    [Authorize(Roles = "Provider")]
    public Task<IActionResult> Complete(int id) =>
        Move(id, Actor.Provider, new[] { BookingStatuses.InProgress }, BookingStatuses.Completed, null);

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

        // Accepting must not create an overlap with another active booking
        if (to == BookingStatuses.Accepted)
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

        return Ok(new { booking.Id, booking.Status });
    }

    private static (int Recipient, string Title, string Message) BuildNotification(
        Booking b, string to, bool actorIsCustomer, string? reason) =>
        to switch
        {
            BookingStatuses.Accepted => (b.CustomerId, "Booking accepted",
                $"Your booking #{b.Id} was accepted by the provider. Please confirm it."),
            BookingStatuses.Confirmed => (b.ProviderId, "Booking confirmed",
                $"The customer confirmed booking #{b.Id}."),
            BookingStatuses.InProgress => (b.CustomerId, "Service started",
                $"The service for booking #{b.Id} has started."),
            BookingStatuses.Completed => (b.CustomerId, "Service completed",
                $"Booking #{b.Id} is completed. You can now rate the provider."),
            BookingStatuses.Cancelled when actorIsCustomer => (b.ProviderId, "Booking cancelled",
                $"The customer cancelled booking #{b.Id}: {reason}"),
            _ => (b.CustomerId, "Booking cancelled",
                $"The provider cancelled booking #{b.Id}: {reason}")
        };
}
