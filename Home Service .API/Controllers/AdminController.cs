using HomeServices.Api.Data;
using HomeServices.Api.Dtos;
using HomeServices.Api.Extensions;
using HomeServices.Api.Models;
using HomeServices.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HomeServices.Api.Controllers;

[ApiController]
[Route("api/admin")]
[Authorize(Roles = "Admin")]
public class AdminController(AppDbContext db, IWebHostEnvironment env, IConfiguration config) : ControllerBase
{
    // ---------- Dashboard numbers ----------

    [HttpGet("stats")]
    public async Task<IActionResult> Stats()
    {
        var services = await db.ServiceCategories.CountAsync(c => c.IsActive == true);
        var providers = await db.ProviderProfiles.CountAsync();
        var approved = await db.ProviderProfiles.CountAsync(p => p.VerificationStatus == "Approved");
        var pendingProviders = await db.ProviderProfiles.CountAsync(p => p.VerificationStatus == "Pending");
        var customers = await db.Users.CountAsync(u => u.Role == "Customer");
        var totalBookings = await db.Bookings.CountAsync();
        var volume = await db.Bookings.Where(b => b.Status != BookingStatuses.Cancelled)
            .SumAsync(b => (decimal?)b.TotalPrice) ?? 0m;
        var completedVolume = await db.Bookings.Where(b => b.Status == BookingStatuses.Completed)
            .SumAsync(b => (decimal?)b.TotalPrice) ?? 0m;

        return Ok(new
        {
            services,
            providers,
            approvedProviders = approved,
            pendingProviders,
            customers,
            totalBookings,
            platformVolume = volume,
            completedVolume
        });
    }

    // ---------- Identity verification queue ----------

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
                        u.Address,
                        u.IsActive,
                        p.Headline,
                        p.ExperienceYears,
                        p.VerificationStatus,
                        p.AverageRating,
                        p.RatingsCount
                    };

        if (!string.IsNullOrWhiteSpace(status))
            query = query.Where(x => x.VerificationStatus == status);

        var rows = await query.ToListAsync();
        var ids = rows.Select(r => r.UserId).ToList();
        var docs = await db.Set<UserDocument>().AsNoTracking()
            .Where(d => ids.Contains(d.UserId))
            .Select(d => new { d.UserId, d.DocumentType })
            .ToListAsync();

        bool DocsComplete(int userId) =>
            docs.Any(d => d.UserId == userId && d.DocumentType == "NationalId")
            && docs.Any(d => d.UserId == userId && d.DocumentType == "CriminalRecord");

        // Pending first (the queue), then the rest
        return Ok(rows
            .OrderBy(r => r.VerificationStatus == "Pending" ? 0 : 1)
            .ThenBy(r => r.UserId)
            .Select(r => new
            {
                r.UserId,
                r.FullName,
                r.Email,
                r.PhoneNumber,
                r.Address,
                r.IsActive,
                r.Headline,
                r.ExperienceYears,
                r.VerificationStatus,
                r.AverageRating,
                r.RatingsCount,
                DocumentsComplete = DocsComplete(r.UserId)
            }));
    }

    // "Applicant Details & Documents"
    [HttpGet("providers/{id:int}")]
    public async Task<IActionResult> GetProvider(int id)
    {
        var profile = await db.ProviderProfiles.AsNoTracking().FirstOrDefaultAsync(p => p.UserId == id);
        if (profile is null) return NotFound();

        var user = await db.Users.AsNoTracking().FirstAsync(u => u.Id == id);
        var identity = await db.Set<UserDocument>().AsNoTracking()
            .Where(d => d.UserId == id)
            .Select(d => new { d.DocumentType, d.UploadedAt })
            .ToListAsync();
        var linkDocs = await db.ProviderDocuments.AsNoTracking()
            .Where(d => d.ProviderId == id)
            .Select(d => new { d.Id, d.DocumentType, d.FileUrl, d.UploadedAt })
            .ToListAsync();

        var nationalId = identity.FirstOrDefault(d => d.DocumentType == "NationalId");
        var criminalRecord = identity.FirstOrDefault(d => d.DocumentType == "CriminalRecord");

        return Ok(new
        {
            user.Id,
            user.FullName,
            Role = user.Role,
            user.Email,
            user.PhoneNumber,
            user.DateOfBirth,
            user.Address,
            profile.Headline,
            profile.Bio,
            profile.ExperienceYears,
            profile.VerificationStatus,
            profile.RejectionReason,
            NationalIdUploaded = nationalId is not null,
            NationalIdUploadedAt = nationalId?.UploadedAt,
            CriminalRecordUploaded = criminalRecord is not null,
            CriminalRecordUploadedAt = criminalRecord?.UploadedAt,
            DocumentsComplete = nationalId is not null && criminalRecord is not null,
            LinkDocuments = linkDocs
        });
    }

    // Returns the uploaded image (type: NationalId or CriminalRecord)
    [HttpGet("users/{id:int}/documents/{type}")]
    public async Task<IActionResult> DownloadDocument(int id, string type)
    {
        var doc = await db.Set<UserDocument>().AsNoTracking()
            .FirstOrDefaultAsync(d => d.UserId == id && d.DocumentType == type);
        if (doc is null) return NotFound();

        var root = Path.GetFullPath(Path.Combine(env.ContentRootPath, "App_Data"));
        var full = Path.GetFullPath(Path.Combine(env.ContentRootPath, doc.StoredPath));
        if (!full.StartsWith(root, StringComparison.OrdinalIgnoreCase) || !System.IO.File.Exists(full))
            return NotFound();

        Response.Headers["Cache-Control"] = "no-store";
        return PhysicalFile(full, doc.ContentType);
    }

    [HttpPost("providers/{id:int}/approve")]
    public async Task<IActionResult> Approve(int id)
    {
        var profile = await db.ProviderProfiles.FirstOrDefaultAsync(p => p.UserId == id);
        if (profile is null) return NotFound();

        // The identity documents are required before approval
        // (to skip this check while testing: dotnet user-secrets set "Verification:RequireDocuments" "false")
        var requireDocs = config.GetValue<bool?>("Verification:RequireDocuments") ?? true;
        if (requireDocs)
        {
            var types = await db.Set<UserDocument>()
                .Where(d => d.UserId == id)
                .Select(d => d.DocumentType)
                .ToListAsync();
            if (!(types.Contains("NationalId") && types.Contains("CriminalRecord")))
                return BadRequest(new
                {
                    message = "The provider must upload both the National ID and the Criminal Record certificate before approval."
                });
        }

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
            .Select(u => new { u.Id, u.FullName, u.Email, u.PhoneNumber, u.Address, u.Role, u.IsActive, u.CreatedAt })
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
