using HomeServices.Api.Data;
using HomeServices.Api.Dtos;
using HomeServices.Api.Extensions;
using HomeServices.Api.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HomeServices.Api.Controllers;

// The logged-in provider manages his own profile and verification documents.
[ApiController]
[Route("api/providers/me")]
[Authorize(Roles = "Provider")]
public class ProvidersController(AppDbContext db) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> GetMine()
    {
        var uid = User.GetUserId();
        var profile = await db.ProviderProfiles.AsNoTracking().FirstOrDefaultAsync(p => p.UserId == uid);
        if (profile is null) return NotFound();

        var user = await db.Users.AsNoTracking().FirstAsync(u => u.Id == uid);
        var docs = await db.ProviderDocuments.AsNoTracking()
            .Where(d => d.ProviderId == uid)
            .Select(d => new { d.Id, d.DocumentType, d.FileUrl, d.UploadedAt })
            .ToListAsync();

        return Ok(new
        {
            user.FullName,
            user.Email,
            user.PhoneNumber,
            profile.Bio,
            profile.ExperienceYears,
            profile.VerificationStatus,
            profile.RejectionReason,
            profile.AverageRating,
            profile.RatingsCount,
            Documents = docs
        });
    }

    [HttpPut]
    public async Task<IActionResult> Update(UpdateProviderProfileDto dto)
    {
        var uid = User.GetUserId();
        var profile = await db.ProviderProfiles.FirstOrDefaultAsync(p => p.UserId == uid);
        if (profile is null) return NotFound();

        profile.Bio = dto.Bio;
        profile.ExperienceYears = (byte)dto.ExperienceYears;
        await db.SaveChangesAsync();
        return Ok(new { message = "Profile updated." });
    }

    [HttpPost("documents")]
    public async Task<IActionResult> AddDocument(AddDocumentDto dto)
    {
        var uid = User.GetUserId();
        var profile = await db.ProviderProfiles.FirstOrDefaultAsync(p => p.UserId == uid);
        if (profile is null) return NotFound();

        var doc = new ProviderDocument
        {
            ProviderId = uid,
            DocumentType = dto.DocumentType.Trim(),
            FileUrl = dto.FileUrl.Trim()
        };
        db.ProviderDocuments.Add(doc);

        // A rejected provider who uploads new documents goes back to review.
        if (profile.VerificationStatus == "Rejected")
        {
            profile.VerificationStatus = "Pending";
            profile.RejectionReason = null;
        }

        await db.SaveChangesAsync();
        return Ok(new { doc.Id });
    }

    [HttpDelete("documents/{id:int}")]
    public async Task<IActionResult> DeleteDocument(int id)
    {
        var uid = User.GetUserId();
        var doc = await db.ProviderDocuments.FirstOrDefaultAsync(d => d.Id == id && d.ProviderId == uid);
        if (doc is null) return NotFound();

        db.ProviderDocuments.Remove(doc);
        await db.SaveChangesAsync();
        return NoContent();
    }
}
