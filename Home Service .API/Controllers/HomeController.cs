using System.Security.Claims;
using HomeServices.Api.Data;
using HomeServices.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HomeServices.Api.Controllers;

public record PopularItem(
    int CategoryId, string Name, string? Description, int ProvidersCount,
    decimal AverageRating, int RatingsCount, PriceInfo? StartingPrice);

// Home screen: popular services and the single search box.
[ApiController]
[Route("api/home")]
[AllowAnonymous]
public class HomeController(AppDbContext db, ProviderCardService cards) : ControllerBase
{
    private static readonly string[] TypeOrder =
        { "Hourly", "Daily", "Monthly", "Yearly", "PerSession", "PerVisit", "PerRequest" };

    private int? ViewerId()
    {
        var value = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        return int.TryParse(value, out var id) ? id : (int?)null;
    }

    // "Popular Services": top rated categories with the starting price
    [HttpGet("popular")]
    public async Task<IActionResult> Popular([FromQuery] int limit = 5)
    {
        limit = Math.Clamp(limit, 1, 20);

        var providers = await (from p in db.ProviderProfiles.AsNoTracking()
                               join u in db.Users.AsNoTracking() on p.UserId equals u.Id
                               where p.VerificationStatus == "Approved" && u.IsActive == true && p.IsAvailable == true
                               select new { p.UserId, p.AverageRating, p.RatingsCount }).ToListAsync();
        var providerIds = providers.Select(p => p.UserId).ToList();

        var services = await db.ProviderServices.AsNoTracking()
            .Where(s => s.IsActive == true && providerIds.Contains(s.ProviderId))
            .ToListAsync();
        var serviceIds = services.Select(s => s.Id).ToList();
        var prices = await db.ServicePrices.AsNoTracking()
            .Where(p => serviceIds.Contains(p.ProviderServiceId))
            .ToListAsync();
        var categories = await db.ServiceCategories.AsNoTracking()
            .Where(c => c.IsActive == true)
            .ToListAsync();

        var items = new List<PopularItem>();
        foreach (var c in categories)
        {
            var catServices = services.Where(s => s.CategoryId == c.Id).ToList();
            var catProviderIds = catServices.Select(s => s.ProviderId).Distinct().ToList();
            var catServiceIds = catServices.Select(s => s.Id).ToHashSet();
            var catPrices = prices.Where(p => catServiceIds.Contains(p.ProviderServiceId)).ToList();
            if (catProviderIds.Count == 0 || catPrices.Count == 0) continue;

            var catProfiles = providers.Where(p => catProviderIds.Contains(p.UserId)).ToList();
            var totalCount = catProfiles.Sum(p => p.RatingsCount);
            var average = totalCount > 0
                ? catProfiles.Sum(p => p.AverageRating * p.RatingsCount) / totalCount
                : 0m;

            PriceInfo? starting = null;
            foreach (var type in TypeOrder)
            {
                var ofType = catPrices.Where(p => p.BookingType == type).ToList();
                if (ofType.Count > 0)
                {
                    starting = new PriceInfo(type, ofType.Min(p => p.Price));
                    break;
                }
            }

            items.Add(new PopularItem(
                c.Id, c.Name, c.Description, catProviderIds.Count,
                Math.Round(average, 1), totalCount, starting));
        }

        var top = items
            .OrderByDescending(i => i.AverageRating)
            .ThenByDescending(i => i.RatingsCount)
            .ThenByDescending(i => i.ProvidersCount)
            .Take(limit)
            .ToList();

        return Ok(top.Select((i, index) => new
        {
            i.CategoryId,
            i.Name,
            i.Description,
            i.ProvidersCount,
            i.AverageRating,
            i.RatingsCount,
            i.StartingPrice,
            IsTopRated = index == 0 && i.RatingsCount > 0
        }));
    }

    // One search box for categories and providers
    [HttpGet("search")]
    public async Task<IActionResult> Search([FromQuery] string? q, [FromQuery] int limit = 10)
    {
        var term = (q ?? "").Trim();
        if (term.Length == 0)
            return Ok(new { query = "", categories = new object[0], providers = new object[0] });
        limit = Math.Clamp(limit, 1, 30);

        var categories = await db.ServiceCategories.AsNoTracking()
            .Where(c => c.IsActive == true
                        && (c.Name.Contains(term) || (c.Description != null && c.Description.Contains(term))))
            .Select(c => new { c.Id, c.Name, c.Description })
            .ToListAsync();
        var categoryIds = categories.Select(c => c.Id).ToList();

        var prices = db.ServicePrices.AsNoTracking().AsQueryable();
        var services = db.ProviderServices.AsNoTracking()
            .Where(s => s.IsActive == true && prices.Any(p => p.ProviderServiceId == s.Id));

        var ids = await (from p in db.ProviderProfiles.AsNoTracking()
                         join u in db.Users.AsNoTracking() on p.UserId equals u.Id
                         where p.VerificationStatus == "Approved"
                               && u.IsActive == true
                               && p.IsAvailable == true
                               && services.Any(s => s.ProviderId == p.UserId)
                               && (u.FullName.Contains(term)
                                   || (p.Headline != null && p.Headline.Contains(term))
                                   || services.Any(s => s.ProviderId == p.UserId
                                                        && (s.Title.Contains(term) || categoryIds.Contains(s.CategoryId))))
                         orderby p.AverageRating descending, p.RatingsCount descending, p.UserId
                         select p.UserId).Take(limit).ToListAsync();

        var providerCards = await cards.BuildAsync(ids, ViewerId(), services, prices);
        return Ok(new { query = term, categories, providers = providerCards });
    }
}
