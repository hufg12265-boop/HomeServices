using HomeServices.Api.Data;
using HomeServices.Api.Dtos;
using HomeServices.Api.Extensions;
using HomeServices.Api.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HomeServices.Api.Controllers;

[ApiController]
[Route("api/admin")]
[Authorize(Roles = "Admin")]
public class AdminController(AppDbContext db) : ControllerBase
{
    // ---------- Providers verification ----------

    [HttpGet("providers")]
    public async Task<IActionResult> GetProviders([FromQuery] string? status)
    {
        var query = from p in db.ProviderProfiles.AsNoTracking()
                    join u in db.Users.AsNoTracking() on p.UserId equals u.Id
                    select new
                    {
                        p.UserId,
                        u.FullName,
                        u.Email,
                        u.PhoneNumber,
                        u.IsActive,
                        p.ExperienceYears,
                        p.VerificationStatus,
                        p.AverageRating,
                        p.RatingsCount
                    };

        if (!string.IsNullOrWhiteSpace(status))
            query = query.Where(x => x.VerificationStatus == status);

        return Ok(await query.OrderBy(x => x.UserId).ToListAsync());
    }

    [HttpGet("providers/{id:int}")]
    public async Task<IActionResult> GetProvider(int id)
    {
        var profile = await db.ProviderProfiles.AsNoTracking().FirstOrDefaultAsync(p => p.UserId == id);
        if (profile is null) return NotFound();

        var user = await db.Users.AsNoTracking().FirstAsync(u => u.Id == id);
        var docs = await db.ProviderDocuments.AsNoTracking()
            .Where(d => d.ProviderId == id)
            .Select(d => new { d.Id, d.DocumentType, d.FileUrl, d.UploadedAt })
            .ToListAsync();

        return Ok(new
        {
            user.Id,
            user.FullName,
            user.Email,
            user.PhoneNumber,
            profile.Bio,
            profile.ExperienceYears,
            profile.VerificationStatus,
            profile.RejectionReason,
            Documents = docs
        });
    }

    [HttpPost("providers/{id:int}/approve")]
    public async Task<IActionResult> Approve(int id)
    {
        var profile = await db.ProviderProfiles.FirstOrDefaultAsync(p => p.UserId == id);
        if (profile is null) return NotFound();

        profile.VerificationStatus = "Approved";
        profile.RejectionReason = null;

        db.Notifications.Add(new Notification
        {
            UserId = id,
            Title = "Account approved",
            Message = "Your provider account has been approved. You can now offer your services.",
            Type = "ProviderVerification"
        });

        await db.SaveChangesAsync();
        return Ok(new { message = "Provider approved." });
    }

    [HttpPost("providers/{id:int}/reject")]
    public async Task<IActionResult> Reject(int id, RejectProviderDto dto)
    {
        var profile = await db.ProviderProfiles.FirstOrDefaultAsync(p => p.UserId == id);
        if (profile is null) return NotFound();

        profile.VerificationStatus = "Rejected";
        profile.RejectionReason = dto.Reason.Trim();

        db.Notifications.Add(new Notification
        {
            UserId = id,
            Title = "Account rejected",
            Message = "Your provider account was rejected: " + dto.Reason.Trim(),
            Type = "ProviderVerification"
        });

        await db.SaveChangesAsync();
        return Ok(new { message = "Provider rejected." });
    }

    // ---------- Users management ----------

    [HttpGet("users")]
    public async Task<IActionResult> GetUsers([FromQuery] string? role)
    {
        var query = db.Users.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(role))
            query = query.Where(u => u.Role == role);

        return Ok(await query
            .OrderBy(u => u.Id)
            .Select(u => new { u.Id, u.FullName, u.Email, u.PhoneNumber, u.Role, u.IsActive, u.CreatedAt })
            .ToListAsync());
    }

    [HttpPatch("users/{id:int}/status")]
    public async Task<IActionResult> SetUserStatus(int id, UserStatusDto dto)
    {
        if (id == User.GetUserId())
            return BadRequest(new { message = "You cannot change your own status." });

        var user = await db.Users.FindAsync(id);
        if (user is null) return NotFound();

        user.IsActive = dto.IsActive;
        await db.SaveChangesAsync();
        return Ok(new { message = dto.IsActive ? "User activated." : "User deactivated." });
    }
}
