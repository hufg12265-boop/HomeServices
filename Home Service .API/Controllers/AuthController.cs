using HomeServices.Api.Data;
using HomeServices.Api.Dtos;
using HomeServices.Api.Extensions;
using HomeServices.Api.Models;
using HomeServices.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HomeServices.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public class AuthController(AppDbContext db, IPasswordHasher<User> hasher, TokenService tokens) : ControllerBase
{
    private static readonly string[] Languages = { "en", "ar" };

    [HttpPost("register")]
    public async Task<IActionResult> Register(RegisterDto dto)
    {
        if (dto.Role != "Customer" && dto.Role != "Provider")
            return BadRequest(new { message = "Role must be Customer or Provider." });

        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        if (dto.DateOfBirth < new DateOnly(1900, 1, 1) || dto.DateOfBirth > today)
            return BadRequest(new { message = "Date of birth is not valid." });

        var email = dto.Email.Trim().ToLowerInvariant();
        if (await db.Users.AnyAsync(u => u.Email == email))
            return Conflict(new { message = "Email is already registered." });

        var user = new User
        {
            FullName = dto.FullName.Trim(),
            Email = email,
            PhoneNumber = dto.PhoneNumber,
            DateOfBirth = dto.DateOfBirth,
            Address = dto.Address.Trim(),
            Language = "en",
            NotificationsEnabled = true,
            Role = dto.Role,
            IsActive = true,
            PasswordHash = ""
        };
        user.PasswordHash = hasher.HashPassword(user, dto.Password);

        await using var tx = await db.Database.BeginTransactionAsync();
        db.Users.Add(user);
        await db.SaveChangesAsync();

        if (dto.Role == "Customer")
            db.CustomerProfiles.Add(new CustomerProfile { UserId = user.Id, DefaultAddress = user.Address });
        else
            db.ProviderProfiles.Add(new ProviderProfile { UserId = user.Id, VerificationStatus = "Pending" });

        await db.SaveChangesAsync();
        await tx.CommitAsync();

        // The app uploads the ID documents right after this, using the returned token.
        return Ok(BuildResponse(user));
    }

    [HttpPost("login")]
    public async Task<IActionResult> Login(LoginDto dto)
    {
        var email = dto.Email.Trim().ToLowerInvariant();
        var user = await db.Users.FirstOrDefaultAsync(u => u.Email == email);

        if (user is null ||
            hasher.VerifyHashedPassword(user, user.PasswordHash, dto.Password) == PasswordVerificationResult.Failed)
            return Unauthorized(new { message = "Invalid email or password." });

        if (user.IsActive != true)
            return StatusCode(403, new { message = "This account is disabled." });

        return Ok(BuildResponse(user));
    }

    [Authorize]
    [HttpGet("me")]
    public async Task<IActionResult> Me()
    {
        var uid = User.GetUserId();
        var user = await db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == uid);
        if (user is null) return Unauthorized();

        var docTypes = await db.Set<UserDocument>().AsNoTracking()
            .Where(d => d.UserId == uid)
            .Select(d => d.DocumentType)
            .ToListAsync();
        var docsComplete = docTypes.Contains("NationalId") && docTypes.Contains("CriminalRecord");

        object? provider = null;
        if (user.Role == "Provider")
        {
            provider = await db.ProviderProfiles.AsNoTracking()
                .Where(p => p.UserId == uid)
                .Select(p => new
                {
                    p.Headline,
                    p.IsAvailable,
                    p.VerificationStatus,
                    p.RejectionReason,
                    p.ExperienceYears,
                    p.AverageRating,
                    p.RatingsCount
                })
                .FirstOrDefaultAsync();
        }

        return Ok(new
        {
            user.Id,
            user.FullName,
            user.Email,
            user.PhoneNumber,
            user.DateOfBirth,
            user.Address,
            user.Role,
            user.Language,
            user.NotificationsEnabled,
            DocumentsComplete = docsComplete,
            Provider = provider
        });
    }

    // Edit Profile (full name + phone)
    [Authorize]
    [HttpPut("me")]
    public async Task<IActionResult> UpdateMe(UpdateProfileDto dto)
    {
        var uid = User.GetUserId();
        var user = await db.Users.FirstOrDefaultAsync(u => u.Id == uid);
        if (user is null) return Unauthorized();

        user.FullName = dto.FullName.Trim();
        user.PhoneNumber = dto.PhoneNumber;
        if (dto.Address is not null) user.Address = dto.Address.Trim();
        await db.SaveChangesAsync();

        return Ok(new { user.FullName, user.PhoneNumber, user.Address });
    }

    // Preferences: language and notifications switch
    [Authorize]
    [HttpPut("me/settings")]
    public async Task<IActionResult> UpdateSettings(SettingsDto dto)
    {
        if (!Languages.Contains(dto.Language))
            return BadRequest(new { message = "Language must be 'en' or 'ar'." });

        var uid = User.GetUserId();
        var user = await db.Users.FirstOrDefaultAsync(u => u.Id == uid);
        if (user is null) return Unauthorized();

        user.Language = dto.Language;
        user.NotificationsEnabled = dto.NotificationsEnabled;
        await db.SaveChangesAsync();

        return Ok(new { user.Language, user.NotificationsEnabled });
    }

    private AuthResponseDto BuildResponse(User user)
    {
        var (token, expires) = tokens.Create(user);
        return new AuthResponseDto(token, expires, user.Id, user.FullName, user.Role);
    }
}
