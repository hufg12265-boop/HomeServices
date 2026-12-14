using HomeServices.Api.Data;
using HomeServices.Api.Models;
using Microsoft.EntityFrameworkCore;

namespace HomeServices.Api.Services;

public record PriceInfo(string BookingType, decimal Price);

public record ServiceCard(
    int Id, string Title, string? Description, int CategoryId, string? CategoryName, List<PriceInfo> Prices);

public record ProviderCard(
    int UserId, string FullName, string? Headline, string? Bio, int ExperienceYears,
    decimal AverageRating, int RatingsCount, bool IsAvailable, bool IsFavorite,
    PriceInfo? StartingPrice, List<ServiceCard> Services);

// Builds the provider cards shown in the app (category list, search, favorites).
public class ProviderCardService(AppDbContext db)
{
    private static readonly string[] TypeOrder =
        { "Hourly", "Daily", "Monthly", "Yearly", "PerSession", "PerVisit", "PerRequest" };

    public async Task<List<ProviderCard>> BuildAsync(
        List<int> providerIds, int? viewerId,
        IQueryable<ProviderService> services, IQueryable<ServicePrice> prices)
    {
        var result = new List<ProviderCard>();
        if (providerIds.Count == 0) return result;

        var profiles = await (from p in db.ProviderProfiles.AsNoTracking()
                              join u in db.Users.AsNoTracking() on p.UserId equals u.Id
                              where providerIds.Contains(p.UserId)
                              select new
                              {
                                  p.UserId,
                                  u.FullName,
                                  p.Headline,
                                  p.Bio,
                                  p.ExperienceYears,
                                  p.AverageRating,
                                  p.RatingsCount,
                                  p.IsAvailable
                              }).ToListAsync();

        var svc = await services.Where(s => providerIds.Contains(s.ProviderId)).OrderBy(s => s.Id).ToListAsync();
        var svcIds = svc.Select(s => s.Id).ToList();
        var pr = await prices.Where(p => svcIds.Contains(p.ProviderServiceId)).ToListAsync();
        var categories = await db.ServiceCategories.AsNoTracking().ToDictionaryAsync(c => c.Id, c => c.Name);

        var favorites = new HashSet<int>();
        if (viewerId.HasValue)
        {
            var vid = viewerId.Value;
            var favIds = await db.Set<Favorite>().AsNoTracking()
                .Where(f => f.CustomerId == vid && providerIds.Contains(f.ProviderId))
                .Select(f => f.ProviderId)
                .ToListAsync();
            favorites = favIds.ToHashSet();
        }

        foreach (var id in providerIds)
        {
            var p = profiles.FirstOrDefault(x => x.UserId == id);
            if (p is null) continue;

            var cards = svc.Where(s => s.ProviderId == id)
                .Select(s => new ServiceCard(
                    s.Id,
                    s.Title,
                    s.Description,
                    s.CategoryId,
                    categories.GetValueOrDefault(s.CategoryId),
                    pr.Where(x => x.ProviderServiceId == s.Id)
                      .Select(x => new PriceInfo(x.BookingType, x.Price))
                      .ToList()))
                .ToList();

            // "Starting from X EGP / per hour": cheapest price of the most common booking type
            var allPrices = cards.SelectMany(c => c.Prices).ToList();
            PriceInfo? starting = null;
            foreach (var type in TypeOrder)
            {
                var ofType = allPrices.Where(x => x.BookingType == type).ToList();
                if (ofType.Count > 0)
                {
                    starting = ofType.OrderBy(x => x.Price).First();
                    break;
                }
            }

            result.Add(new ProviderCard(
                p.UserId, p.FullName, p.Headline, p.Bio, p.ExperienceYears,
                p.AverageRating, p.RatingsCount, p.IsAvailable == true,
                favorites.Contains(id), starting, cards));
        }

        return result;
    }
}
