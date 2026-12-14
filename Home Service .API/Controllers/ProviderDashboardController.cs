using HomeServices.Api.Data;
using HomeServices.Api.Dtos;
using HomeServices.Api.Extensions;
using HomeServices.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HomeServices.Api.Controllers;

// Provider dashboard: stats, customer requests and the "Available for new requests" switch.
[ApiController]
[Route("api/providers/me")]
[Authorize(Roles = "Provider")]
public class ProviderDashboardController(AppDbContext db) : ControllerBase
{
    private static readonly string[] ActiveStatuses =
    {
        BookingStatuses.Pending, BookingStatuses.Accepted,
        BookingStatuses.Confirmed, BookingStatuses.InProgress
    };

    [HttpGet("dashboard")]
    public async Task<IActionResult> Dashboard()
    {
        var uid = User.GetUserId();
        var profile = await db.ProviderProfiles.AsNoTracking().FirstOrDefaultAsync(p => p.UserId == uid);
        if (profile is null) return NotFound();
        var user = await db.Users.AsNoTracking().FirstAsync(u => u.Id == uid);

        var mine = db.Bookings.AsNoTracking().Where(b => b.ProviderId == uid);
        var pending = await mine.CountAsync(b => b.Status == BookingStatuses.Pending);
        var completedCount = await mine.CountAsync(b => b.Status == BookingStatuses.Completed);
        var earnings = await mine.Where(b => b.Status == BookingStatuses.Completed)
            .SumAsync(b => (decimal?)b.TotalPrice) ?? 0m;

        var recent = await mine.Where(b => ActiveStatuses.Contains(b.Status))
            .OrderByDescending(b => b.CreatedAt)
            .Take(20)
            .ToListAsync();

        var serviceIds = recent.Select(b => b.ProviderServiceId).Distinct().ToList();
        var customerIds = recent.Select(b => b.CustomerId).Distinct().ToList();
        var serviceCategory = await db.ProviderServices.AsNoTracking()
            .Where(s => serviceIds.Contains(s.Id))
            .ToDictionaryAsync(s => s.Id, s => s.CategoryId);
        var categories = await db.ServiceCategories.AsNoTracking().ToDictionaryAsync(c => c.Id, c => c.Name);
        var customers = await db.Users.AsNoTracking()
            .Where(u => customerIds.Contains(u.Id))
            .ToDictionaryAsync(u => u.Id, u => u.FullName);

        string? CategoryName(int serviceId) =>
            serviceCategory.TryGetValue(serviceId, out var categoryId)
                ? categories.GetValueOrDefault(categoryId)
                : null;

        return Ok(new
        {
            user.FullName,
            profile.Headline,
            profile.VerificationStatus,
            IsAvailable = profile.IsAvailable == true,
            PendingRequests = pending,
            CompletedBookings = completedCount,
            Earnings = earnings,
            Requests = recent.Select(b => new
            {
                b.Id,
                BookingCode = BookingCodes.From(b.Id),
                b.Status,
                CategoryName = CategoryName(b.ProviderServiceId),
                CustomerName = customers.GetValueOrDefault(b.CustomerId),
                b.Address,
                b.StartDateTime,
                b.EndDateTime,
                b.Quantity,
                b.BookingType,
                b.TotalPrice
            })
        });
    }

    // "Available for new requests" switch
    [HttpPut("status")]
    public async Task<IActionResult> SetStatus(AvailabilityStatusDto dto)
    {
        var uid = User.GetUserId();
        var profile = await db.ProviderProfiles.FirstOrDefaultAsync(p => p.UserId == uid);
        if (profile is null) return NotFound();

        profile.IsAvailable = dto.IsAvailable;
        await db.SaveChangesAsync();
        return Ok(new { isAvailable = dto.IsAvailable });
    }
}
