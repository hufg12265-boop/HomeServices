using System.Security.Claims;
using HomeServices.Api.Data;
using HomeServices.Api.Models;
using HomeServices.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HomeServices.Api.Controllers;

// Public catalog: customers search and view approved providers.
// If a customer token is sent, every provider also carries "isFavorite".
[ApiController]
[Route("api/providers")]
[AllowAnonymous]
public class CatalogController(AppDbContext db, ProviderCardService cards) : ControllerBase
{
    private int? ViewerId()
    {
        var value = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        return int.TryParse(value, out var id) ? id : (int?)null;
    }

    [HttpGet]
    public async Task<IActionResult> Search(
        [FromQuery] int? categoryId,
        [FromQuery] string? bookingType,
        [FromQuery] decimal? minPrice,
        [FromQuery] decimal? maxPrice,
        [FromQuery] decimal? minRating,
        [FromQuery] string? q,
        [FromQuery] string sort = "rating",
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 10)
    {
        page = Math.Max(page, 1);
        pageSize = Math.Clamp(pageSize, 1, 50);

        // Prices that match the filters
        var priceFilter = db.ServicePrices.AsNoTracking().AsQueryable();
        if (!string.IsNullOrWhiteSpace(bookingType))
            priceFilter = priceFilter.Where(p => p.BookingType == bookingType);
        if (minPrice.HasValue)
            priceFilter = priceFilter.Where(p => p.Price >= minPrice.Value);
        if (maxPrice.HasValue)
            priceFilter = priceFilter.Where(p => p.Price <= maxPrice.Value);

        // Active services (in the category) that have at least one matching price
        var services = db.ProviderServices.AsNoTracking().Where(s => s.IsActive == true);
        if (categoryId.HasValue)
            services = services.Where(s => s.CategoryId == categoryId.Value);
        services = services.Where(s => priceFilter.Any(p => p.ProviderServiceId == s.Id));

        // Approved, active providers who are "available for new requests"
        var query = from p in db.ProviderProfiles.AsNoTracking()
                    join u in db.Users.AsNoTracking() on p.UserId equals u.Id
                    where p.VerificationStatus == "Approved"
                          && u.IsActive == true
                          && p.IsAvailable == true
                          && services.Any(s => s.ProviderId == p.UserId)
                    select new
                    {
                        p.UserId,
                        u.FullName,
                        p.Headline,
                        p.ExperienceYears,
                        p.AverageRating,
                        p.RatingsCount
                    };

        if (minRating.HasValue)
            query = query.Where(x => x.AverageRating >= minRating.Value);

        if (!string.IsNullOrWhiteSpace(q))
        {
            var term = q.Trim();
            query = query.Where(x => x.FullName.Contains(term)
                                     || (x.Headline != null && x.Headline.Contains(term)));
        }

        query = (sort ?? "").ToLowerInvariant() switch
        {
            "experience" => query.OrderByDescending(x => x.ExperienceYears).ThenBy(x => x.UserId),
            "name" => query.OrderBy(x => x.FullName).ThenBy(x => x.UserId),
            _ => query.OrderByDescending(x => x.AverageRating)
                      .ThenByDescending(x => x.RatingsCount)
                      .ThenBy(x => x.UserId)
        };

        var total = await query.CountAsync();
        var ids = await query.Skip((page - 1) * pageSize).Take(pageSize)
            .Select(x => x.UserId)
            .ToListAsync();

        var items = await cards.BuildAsync(ids, ViewerId(), services, priceFilter);
        return Ok(new { total, page, pageSize, items });
    }

    [HttpGet("{id:int}")]
    public async Task<IActionResult> GetProvider(int id)
    {
        var visible = await (from p in db.ProviderProfiles
                             join u in db.Users on p.UserId equals u.Id
                             where p.UserId == id && p.VerificationStatus == "Approved" && u.IsActive == true
                             select p.UserId).AnyAsync();
        if (!visible) return NotFound();

        var services = db.ProviderServices.AsNoTracking().Where(s => s.IsActive == true);
        var prices = db.ServicePrices.AsNoTracking().AsQueryable();
        var list = await cards.BuildAsync(new List<int> { id }, ViewerId(), services, prices);

        var availability = await db.Set<ProviderAvailability>().AsNoTracking()
            .Where(a => a.ProviderId == id)
            .OrderBy(a => a.DayOfWeek).ThenBy(a => a.StartTime)
            .ToListAsync();

        var reviews = await db.Reviews.AsNoTracking()
            .Where(r => r.ProviderId == id && r.IsHidden == false)
            .OrderByDescending(r => r.CreatedAt)
            .Take(10)
            .Select(r => new { r.Rating, r.Comment, r.CreatedAt })
            .ToListAsync();

        return Ok(new
        {
            provider = list.FirstOrDefault(),
            availability = availability.Select(a => new
            {
                a.DayOfWeek,
                StartTime = a.StartTime.ToString("HH:mm"),
                EndTime = a.EndTime.ToString("HH:mm")
            }),
            reviews
        });
    }
}
