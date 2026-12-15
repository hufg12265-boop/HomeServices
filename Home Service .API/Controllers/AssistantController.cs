using HomeServices.Api.Data;
using HomeServices.Api.Dtos;
using HomeServices.Api.Extensions;
using HomeServices.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;

namespace HomeServices.Api.Controllers;

// "AI Smart Service Assistant": describe the problem, get the best category and providers.
[ApiController]
[Route("api/assistant")]
[Authorize(Roles = "Customer")]
public class AssistantController(
    AppDbContext db, AssistantService assistant, ProviderCardService cards, IMemoryCache cache) : ControllerBase
{
    [HttpPost("recommend")]
    public async Task<IActionResult> Recommend(AssistantRequestDto dto, CancellationToken ct)
    {
        var uid = User.GetUserId();

        // Simple limit: 10 requests per minute for each customer
        var cacheKey = $"assistant:{uid}";
        var used = cache.TryGetValue(cacheKey, out int count) ? count : 0;
        if (used >= 10)
            return StatusCode(429, new { message = "Too many requests. Please try again in a minute." });
        cache.Set(cacheKey, used + 1, TimeSpan.FromMinutes(1));

        var result = await assistant.RecommendAsync(dto.Message.Trim(), ct);

        var providers = new List<ProviderCard>();
        if (!result.Emergency && result.Category is not null)
        {
            var categoryId = result.Category.Id;
            var prices = db.ServicePrices.AsNoTracking().AsQueryable();
            var services = db.ProviderServices.AsNoTracking()
                .Where(s => s.IsActive == true && s.CategoryId == categoryId
                            && prices.Any(p => p.ProviderServiceId == s.Id));

            var ids = await (from p in db.ProviderProfiles.AsNoTracking()
                             join u in db.Users.AsNoTracking() on p.UserId equals u.Id
                             where p.VerificationStatus == "Approved"
                                   && u.IsActive == true
                                   && p.IsAvailable == true
                                   && services.Any(s => s.ProviderId == p.UserId)
                             orderby p.AverageRating descending, p.RatingsCount descending, p.UserId
                             select p.UserId).Take(3).ToListAsync(ct);

            providers = await cards.BuildAsync(ids, uid, services, prices);
        }

        return Ok(new
        {
            source = result.Source,
            emergency = result.Emergency,
            emergencyMessage = result.Emergency
                ? "لو الحالة طارئة اتصل بالإسعاف على 123 فورًا. خدمات التطبيق مش مناسبة للطوارئ."
                : null,
            category = result.Category,
            reason = result.Reason,
            alternatives = result.Alternatives,
            providers
        });
    }
}
