using System.Security.Cryptography;
using System.Text;
using HomeServices.Api.Data;
using HomeServices.Api.Dtos;
using HomeServices.Api.Models;
using HomeServices.Api.Services;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;

namespace HomeServices.Api.Controllers;

// Forgot password: a 6 digit code (valid for 15 minutes) is sent by email, then the password is reset.
// The codes are kept in memory, so they are lost when the API restarts (fine for this project).
[ApiController]
[Route("api/auth")]
public class PasswordController(
    AppDbContext db, IPasswordHasher<User> hasher, IMemoryCache cache,
    EmailService email, IWebHostEnvironment env) : ControllerBase
{
    private sealed class ResetEntry
    {
        public byte[] CodeHash { get; init; } = Array.Empty<byte>();
        public DateTime ExpiresAt { get; init; }
        public int Attempts { get; set; }
    }

    private static string CacheKey(string address) => "pwreset:" + address;

    private static byte[] Hash(string address, string code) =>
        SHA256.HashData(Encoding.UTF8.GetBytes(address + ":" + code));

    [HttpPost("forgot-password")]
    public async Task<IActionResult> Forgot(ForgotPasswordDto dto)
    {
        var address = dto.Email.Trim().ToLowerInvariant();
        var user = await db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Email == address);

        string? devCode = null;
        if (user is not null && user.IsActive == true)
        {
            var code = RandomNumberGenerator.GetInt32(0, 1_000_000).ToString("D6");
            cache.Set(CacheKey(address),
                new ResetEntry { CodeHash = Hash(address, code), ExpiresAt = DateTime.UtcNow.AddMinutes(15) },
                TimeSpan.FromMinutes(15));

            var sent = await email.TrySendAsync(address, "Home Services password reset",
                $"Your password reset code is {code}. It is valid for 15 minutes.");

            // While developing, without SMTP, the code is returned so the app can be tested
            if (!sent && env.IsDevelopment()) devCode = code;
        }

        // Same answer whether the email exists or not
        return Ok(new { message = "If this email is registered, a reset code was sent.", devCode });
    }

    [HttpPost("reset-password")]
    public async Task<IActionResult> Reset(ResetPasswordDto dto)
    {
        var address = dto.Email.Trim().ToLowerInvariant();
        const string invalid = "The code is invalid or expired.";

        if (!cache.TryGetValue(CacheKey(address), out ResetEntry? entry)
            || entry is null || entry.ExpiresAt < DateTime.UtcNow)
            return BadRequest(new { message = invalid });

        if (entry.Attempts >= 5)
        {
            cache.Remove(CacheKey(address));
            return BadRequest(new { message = "Too many attempts. Please request a new code." });
        }

        entry.Attempts++;
        if (!CryptographicOperations.FixedTimeEquals(entry.CodeHash, Hash(address, dto.Code.Trim())))
            return BadRequest(new { message = invalid });

        var user = await db.Users.FirstOrDefaultAsync(u => u.Email == address);
        if (user is null) return BadRequest(new { message = invalid });

        user.PasswordHash = hasher.HashPassword(user, dto.NewPassword);
        await db.SaveChangesAsync();
        cache.Remove(CacheKey(address));

        return Ok(new { message = "Password updated. You can now log in." });
    }
}
