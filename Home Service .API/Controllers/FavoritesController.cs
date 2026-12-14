using HomeServices.Api.Data;
using HomeServices.Api.Extensions;
using HomeServices.Api.Models;
using HomeServices.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HomeServices.Api.Controllers;

[ApiController]
[Route("api/favorites")]
[Authorize(Roles = "Customer")]
public class FavoritesController(AppDbContext db, ProviderCardService cards) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> List()
    {
        var uid = User.GetUserId();
        var ids = await db.Set<Favorite>().AsNoTracking()
            .Where(f => f.CustomerId == uid)
            .OrderByDescending(f => f.CreatedAt)
            .Select(f => f.ProviderId)
            .ToListAsync();

        var services = db.ProviderServices.AsNoTracking().Where(s => s.IsActive == true);
        var prices = db.ServicePrices.AsNoTracking().AsQueryable();
        return Ok(await cards.BuildAsync(ids, uid, services, prices));
    }

    [HttpPost("{providerId:int}")]
    public async Task<IActionResult> Add(int providerId)
    {
        var uid = User.GetUserId();
        var providerOk = await db.ProviderProfiles
            .AnyAsync(p => p.UserId == providerId && p.VerificationStatus == "Approved");
        if (!providerOk) return NotFound(new { message = "Provider not found." });

        var exists = await db.Set<Favorite>().AnyAsync(f => f.CustomerId == uid && f.ProviderId == providerId);
        if (!exists)
        {
            db.Set<Favorite>().Add(new Favorite { CustomerId = uid, ProviderId = providerId });
            await db.SaveChangesAsync();
        }

        return Ok(new { isFavorite = true });
    }

    [HttpDelete("{providerId:int}")]
    public async Task<IActionResult> Remove(int providerId)
    {
        var uid = User.GetUserId();
        var fav = await db.Set<Favorite>()
            .FirstOrDefaultAsync(f => f.CustomerId == uid && f.ProviderId == providerId);
        if (fav is not null)
        {
            db.Set<Favorite>().Remove(fav);
            await db.SaveChangesAsync();
        }

        return Ok(new { isFavorite = false });
    }
}
