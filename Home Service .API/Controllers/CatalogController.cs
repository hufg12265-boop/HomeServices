using HomeServices.Api.Data;
using HomeServices.Api.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HomeServices.Api.Controllers;

// Public catalog: customers search and view approved providers.
[ApiController]
[Route("api/providers")]
[AllowAnonymous]
public class CatalogController(AppDbContext db) : ControllerBase
{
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

        // Only approved and active providers who have at least one such service
        var query = from p in db.ProviderProfiles.AsNoTracking()
                    join u in db.Users.AsNoTracking() on p.UserId equals u.Id
                    where p.VerificationStatus == "Approved"
                          && u.IsActive == true
                          && services.Any(s => s.ProviderId == p.UserId)
                    select new
                    {
                        p.UserId,
                        u.FullName,
                        p.Bio,
                        p.ExperienceYears,
                        p.AverageRating,
                        p.RatingsCount
                    };

        if (minRating.HasValue)
            query = query.Where(x => x.AverageRating >= minRating.Value);

        if (!string.IsNullOrWhiteSpace(q))
        {
            var term = q.Trim();
            query = query.Where(x => x.FullName.Contains(term));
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
        var items = await query.Skip((page - 1) * pageSize).Take(pageSize).ToListAsync();

        // Load services and prices of the providers in this page
        var providerIds = items.Select(x => x.UserId).ToList();
        var pageServices = await services.Where(s => providerIds.Contains(s.ProviderId)).ToListAsync();
        var serviceIds = pageServices.Select(s => s.Id).ToList();
        var pagePrices = await priceFilter.Where(p => serviceIds.Contains(p.ProviderServiceId)).ToListAsync();
        var categories = await db.ServiceCategories.AsNoTracking().ToDictionaryAsync(c => c.Id, c => c.Name);

        var result = items.Select(x =>
        {
            var svc = pageServices.Where(s => s.ProviderId == x.UserId).ToList();
            var svcIds = svc.Select(s => s.Id).ToHashSet();
            var pr = pagePrices.Where(p => svcIds.Contains(p.ProviderServiceId)).ToList();

            return new
            {
                x.UserId,
                x.FullName,
                x.Bio,
                x.ExperienceYears,
                x.AverageRating,
                x.RatingsCount,
                MinPrice = pr.Count > 0 ? pr.Min(p => p.Price) : (decimal?)null,
                Services = svc.Select(s => new
                {
                    s.Id,
                    s.Title,
                    CategoryName = categories.GetValueOrDefault(s.CategoryId),
                    Prices = pagePrices.Where(p => p.ProviderServiceId == s.Id)
                                       .Select(p => new { p.BookingType, p.Price })
                })
            };
        });

        return Ok(new { total, page, pageSize, items = result });
    }

    [HttpGet("{id:int}")]
    public async Task<IActionResult> GetProvider(int id)
    {
        var provider = await (from p in db.ProviderProfiles.AsNoTracking()
                              join u in db.Users.AsNoTracking() on p.UserId equals u.Id
                              where p.UserId == id && p.VerificationStatus == "Approved" && u.IsActive == true
                              select new
                              {
                                  p.UserId,
                                  u.FullName,
                                  p.Bio,
                                  p.ExperienceYears,
                                  p.AverageRating,
                                  p.RatingsCount
                              }).FirstOrDefaultAsync();
        if (provider is null) return NotFound();

        var services = await db.ProviderServices.AsNoTracking()
            .Where(s => s.ProviderId == id && s.IsActive == true)
            .ToListAsync();
        var serviceIds = services.Select(s => s.Id).ToList();
        var prices = await db.ServicePrices.AsNoTracking()
            .Where(p => serviceIds.Contains(p.ProviderServiceId))
            .ToListAsync();
        var categories = await db.ServiceCategories.AsNoTracking().ToDictionaryAsync(c => c.Id, c => c.Name);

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
            provider.UserId,
            provider.FullName,
            provider.Bio,
            provider.ExperienceYears,
            provider.AverageRating,
            provider.RatingsCount,
            Services = services.Select(s => new
            {
                s.Id,
                s.Title,
                s.Description,
                CategoryName = categories.GetValueOrDefault(s.CategoryId),
                Prices = prices.Where(p => p.ProviderServiceId == s.Id)
                               .Select(p => new { p.BookingType, p.Price })
            }),
            Availability = availability.Select(a => new
            {
                a.DayOfWeek,
                StartTime = a.StartTime.ToString("HH:mm"),
                EndTime = a.EndTime.ToString("HH:mm")
            }),
            Reviews = reviews
        });
    }
}
