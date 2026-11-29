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
    [HttpPost("register")]
    public async Task<IActionResult> Register(RegisterDto dto)
    {
        if (dto.Role != "Customer" && dto.Role != "Provider")
            return BadRequest(new { message = "Role must be Customer or Provider." });

        var email = dto.Email.Trim().ToLowerInvariant();
        if (await db.Users.AnyAsync(u => u.Email == email))
            return Conflict(new { message = "Email is already registered." });

        var user = new User
        {
            FullName = dto.FullName.Trim(),
            Email = email,
            PhoneNumber = dto.PhoneNumber,
            Role = dto.Role,
            IsActive = true,
            PasswordHash = ""
        };
        user.PasswordHash = hasher.HashPassword(user, dto.Password);

        await using var tx = await db.Database.BeginTransactionAsync();
        db.Users.Add(user);
        await db.SaveChangesAsync();

        if (dto.Role == "Customer")
            db.CustomerProfiles.Add(new CustomerProfile { UserId = user.Id });
        else
            db.ProviderProfiles.Add(new ProviderProfile { UserId = user.Id, VerificationStatus = "Pending" });

        await db.SaveChangesAsync();
        await tx.CommitAsync();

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
        var user = await db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == User.GetUserId());
        if (user is null) return Unauthorized();
        return Ok(new { user.Id, user.FullName, user.Email, user.PhoneNumber, user.Role });
    }

    private AuthResponseDto BuildResponse(User user)
    {
        var (token, expires) = tokens.Create(user);
        return new AuthResponseDto(token, expires, user.Id, user.FullName, user.Role);
    }
}
