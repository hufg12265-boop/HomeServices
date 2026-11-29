using HomeServices.Api.Data;
using HomeServices.Api.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace HomeServices.Api.Services;

public static class SeedData
{
    // Creates the first Admin account if none exists.
    public static async Task RunAsync(IServiceProvider services)
    {
        using var scope = services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var config = scope.ServiceProvider.GetRequiredService<IConfiguration>();
        var hasher = scope.ServiceProvider.GetRequiredService<IPasswordHasher<User>>();

        if (await db.Users.AnyAsync(u => u.Role == "Admin")) return;

        var admin = new User
        {
            FullName = "System Admin",
            Email = (config["Seed:AdminEmail"] ?? "admin@homeservices.com").ToLowerInvariant(),
            Role = "Admin",
            IsActive = true,
            PasswordHash = ""
        };
        admin.PasswordHash = hasher.HashPassword(admin, config["Seed:AdminPassword"] ?? "Admin@12345");

        db.Users.Add(admin);
        await db.SaveChangesAsync();
    }
}
