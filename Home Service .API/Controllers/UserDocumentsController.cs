using HomeServices.Api.Data;
using HomeServices.Api.Extensions;
using HomeServices.Api.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HomeServices.Api.Controllers;

// Identity documents (National ID + Criminal Record photo) for every account.
// Files are stored in App_Data (outside the public web folder) and only the admin can view them.
[ApiController]
[Route("api/users/me/documents")]
[Authorize(Roles = "Customer,Provider")]
public class UserDocumentsController(AppDbContext db, IWebHostEnvironment env) : ControllerBase
{
    private static readonly string[] Types = { "NationalId", "CriminalRecord" };
    private const long MaxBytes = 5 * 1024 * 1024;

    [HttpGet]
    public async Task<IActionResult> List()
    {
        var uid = User.GetUserId();
        var docs = await db.Set<UserDocument>().AsNoTracking()
            .Where(d => d.UserId == uid)
            .Select(d => new { d.DocumentType, d.UploadedAt })
            .ToListAsync();

        return Ok(new
        {
            complete = Types.All(t => docs.Any(d => d.DocumentType == t)),
            documents = Types.Select(t => new
            {
                type = t,
                uploaded = docs.Any(d => d.DocumentType == t),
                uploadedAt = docs.Where(d => d.DocumentType == t)
                                 .Select(d => (DateTime?)d.UploadedAt)
                                 .FirstOrDefault()
            })
        });
    }

    // multipart/form-data, the file field must be named "file"
    [HttpPost("{type}")]
    [RequestSizeLimit(6 * 1024 * 1024)]
    public async Task<IActionResult> Upload(string type, IFormFile file)
    {
        if (!Types.Contains(type))
            return BadRequest(new { message = "Type must be NationalId or CriminalRecord." });
        if (file is null || file.Length == 0)
            return BadRequest(new { message = "File is required." });
        if (file.Length > MaxBytes)
            return BadRequest(new { message = "File is too large (max 5 MB)." });

        byte[] bytes;
        using (var ms = new MemoryStream())
        {
            await file.CopyToAsync(ms);
            bytes = ms.ToArray();
        }

        var contentType = DetectImage(bytes);
        if (contentType is null)
            return BadRequest(new { message = "Only JPG, PNG or WEBP images are allowed." });

        var uid = User.GetUserId();
        var storedExt = contentType switch { "image/png" => ".png", "image/webp" => ".webp", _ => ".jpg" };
        var relDir = Path.Combine("App_Data", "documents", uid.ToString());
        var relPath = Path.Combine(relDir, type + storedExt);
        Directory.CreateDirectory(Path.Combine(env.ContentRootPath, relDir));
        await System.IO.File.WriteAllBytesAsync(Path.Combine(env.ContentRootPath, relPath), bytes);

        var originalName = Path.GetFileName(file.FileName);
        if (originalName.Length > 200) originalName = originalName[..200];

        var doc = await db.Set<UserDocument>()
            .FirstOrDefaultAsync(d => d.UserId == uid && d.DocumentType == type);
        if (doc is null)
        {
            db.Set<UserDocument>().Add(new UserDocument
            {
                UserId = uid,
                DocumentType = type,
                FileName = originalName,
                StoredPath = relPath,
                ContentType = contentType,
                SizeBytes = bytes.Length
            });
        }
        else
        {
            var oldPath = doc.StoredPath;
            doc.FileName = originalName;
            doc.StoredPath = relPath;
            doc.ContentType = contentType;
            doc.SizeBytes = bytes.Length;
            doc.UploadedAt = DateTime.UtcNow;

            var oldFull = Path.Combine(env.ContentRootPath, oldPath);
            if (oldPath != relPath && System.IO.File.Exists(oldFull))
                System.IO.File.Delete(oldFull);
        }

        // A rejected provider who uploads new documents goes back to review.
        if (User.IsInRole("Provider"))
        {
            var profile = await db.ProviderProfiles.FirstOrDefaultAsync(p => p.UserId == uid);
            if (profile is not null && profile.VerificationStatus == "Rejected")
            {
                profile.VerificationStatus = "Pending";
                profile.RejectionReason = null;
            }
        }

        await db.SaveChangesAsync();
        return Ok(new { type, uploaded = true });
    }

    // Checks the real file signature (not only the extension)
    private static string? DetectImage(byte[] b)
    {
        if (b.Length > 12 && b[0] == 0xFF && b[1] == 0xD8 && b[2] == 0xFF) return "image/jpeg";
        if (b.Length > 8 && b[0] == 0x89 && b[1] == 0x50 && b[2] == 0x4E && b[3] == 0x47) return "image/png";
        if (b.Length > 12 && b[0] == 'R' && b[1] == 'I' && b[2] == 'F' && b[3] == 'F'
            && b[8] == 'W' && b[9] == 'E' && b[10] == 'B' && b[11] == 'P') return "image/webp";
        return null;
    }
}
