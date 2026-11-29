using HomeServices.Api.Data;
using HomeServices.Api.Dtos;
using HomeServices.Api.Extensions;
using HomeServices.Api.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HomeServices.Api.Controllers;

// The logged-in provider manages his own services and prices.
[ApiController]
[Route("api/providers/me/services")]
[Authorize(Roles = "Provider")]
public class MyServicesController(AppDbContext db) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> GetMine()
    {
        var uid = User.GetUserId();
        var services = await db.ProviderServices.AsNoTracking()
            .Where(s => s.ProviderId == uid)
            .OrderBy(s => s.Id)
            .ToListAsync();

        var ids = services.Select(s => s.Id).ToList();
        var prices = await db.ServicePrices.AsNoTracking()
            .Where(p => ids.Contains(p.ProviderServiceId))
            .ToListAsync();
        var categories = await db.ServiceCategories.AsNoTracking()
            .ToDictionaryAsync(c => c.Id, c => c.Name);

        return Ok(services.Select(s => new
        {
            s.Id,
            s.CategoryId,
            CategoryName = categories.GetValueOrDefault(s.CategoryId),
            s.Title,
            s.Description,
            s.IsActive,
            Prices = prices.Where(p => p.ProviderServiceId == s.Id)
                           .Select(p => new { p.BookingType, p.Price })
        }));
    }

    [HttpPost]
    public async Task<IActionResult> Create(CreateServiceDto dto)
    {
        var uid = User.GetUserId();

        var error = ValidatePrices(dto.Prices);
        if (error is not null) return BadRequest(new { message = error });

        var categoryOk = await db.ServiceCategories.AnyAsync(c => c.Id == dto.CategoryId && c.IsActive == true);
        if (!categoryOk) return BadRequest(new { message = "Category not found or inactive." });

        await using var tx = await db.Database.BeginTransactionAsync();

        var service = new ProviderService
        {
            ProviderId = uid,
            CategoryId = dto.CategoryId,
            Title = dto.Title.Trim(),
            Description = dto.Description,
            IsActive = true
        };
        db.ProviderServices.Add(service);
        await db.SaveChangesAsync();

        db.ServicePrices.AddRange(dto.Prices.Select(p => new ServicePrice
        {
            ProviderServiceId = service.Id,
            BookingType = p.BookingType,
            Price = p.Price
        }));
        await db.SaveChangesAsync();
        await tx.CommitAsync();

        return Ok(new { service.Id });
    }

    [HttpPut("{id:int}")]
    public async Task<IActionResult> Update(int id, UpdateServiceDto dto)
    {
        var uid = User.GetUserId();
        var service = await db.ProviderServices.FirstOrDefaultAsync(s => s.Id == id && s.ProviderId == uid);
        if (service is null) return NotFound();

        var categoryOk = await db.ServiceCategories.AnyAsync(c => c.Id == dto.CategoryId && c.IsActive == true);
        if (!categoryOk) return BadRequest(new { message = "Category not found or inactive." });

        service.CategoryId = dto.CategoryId;
        service.Title = dto.Title.Trim();
        service.Description = dto.Description;
        service.IsActive = dto.IsActive;
        await db.SaveChangesAsync();

        return Ok(new { message = "Service updated." });
    }

    // Replaces the whole price list of a service.
    [HttpPut("{id:int}/prices")]
    public async Task<IActionResult> SetPrices(int id, SetPricesDto dto)
    {
        var uid = User.GetUserId();
        var owned = await db.ProviderServices.AnyAsync(s => s.Id == id && s.ProviderId == uid);
        if (!owned) return NotFound();

        var error = ValidatePrices(dto.Prices);
        if (error is not null) return BadRequest(new { message = error });

        var existing = await db.ServicePrices.Where(p => p.ProviderServiceId == id).ToListAsync();
        var wanted = dto.Prices.ToDictionary(p => p.BookingType);

        foreach (var e in existing)
        {
            if (wanted.TryGetValue(e.BookingType, out var w)) e.Price = w.Price;
            else db.ServicePrices.Remove(e);
        }

        foreach (var w in wanted.Values)
        {
            if (existing.All(e => e.BookingType != w.BookingType))
                db.ServicePrices.Add(new ServicePrice
                {
                    ProviderServiceId = id,
                    BookingType = w.BookingType,
                    Price = w.Price
                });
        }

        await db.SaveChangesAsync();
        return Ok(new { message = "Prices updated." });
    }

    // "Delete" only deactivates the service, so old bookings keep their history.
    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Deactivate(int id)
    {
        var uid = User.GetUserId();
        var service = await db.ProviderServices.FirstOrDefaultAsync(s => s.Id == id && s.ProviderId == uid);
        if (service is null) return NotFound();

        service.IsActive = false;
        await db.SaveChangesAsync();
        return Ok(new { message = "Service deactivated." });
    }

    private static string? ValidatePrices(List<PriceDto> prices)
    {
        if (prices.Count == 0) return "At least one price is required.";

        foreach (var p in prices)
        {
            if (!BookingTypes.All.Contains(p.BookingType))
                return $"Invalid BookingType '{p.BookingType}'. Allowed: {string.Join(", ", BookingTypes.All)}.";
        }

        if (prices.Select(p => p.BookingType).Distinct().Count() != prices.Count)
            return "Each BookingType can appear only once.";

        return null;
    }
}
