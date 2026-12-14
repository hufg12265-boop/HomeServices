using System.ComponentModel.DataAnnotations;

namespace HomeServices.Api.Dtos;

public class RegisterDto
{
    [Required, StringLength(150)] public string FullName { get; set; } = "";
    [Required, EmailAddress, StringLength(256)] public string Email { get; set; } = "";
    [Required, MinLength(6)] public string Password { get; set; } = "";
    [Phone, StringLength(20)] public string? PhoneNumber { get; set; }
    public DateOnly DateOfBirth { get; set; }                       // "yyyy-MM-dd"
    [Required, StringLength(300)] public string Address { get; set; } = "";
    [Required] public string Role { get; set; } = "Customer";        // Customer or Provider
}

public class LoginDto
{
    [Required, EmailAddress] public string Email { get; set; } = "";
    [Required] public string Password { get; set; } = "";
}

public class UpdateProfileDto
{
    [Required, StringLength(150)] public string FullName { get; set; } = "";
    [Phone, StringLength(20)] public string? PhoneNumber { get; set; }
    [StringLength(300)] public string? Address { get; set; }
}

public class SettingsDto
{
    [Required] public string Language { get; set; } = "en";          // en or ar
    public bool NotificationsEnabled { get; set; } = true;
}

public record AuthResponseDto(string Token, DateTime ExpiresAt, int UserId, string FullName, string Role);
