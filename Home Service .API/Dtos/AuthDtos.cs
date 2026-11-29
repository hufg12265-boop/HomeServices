using System.ComponentModel.DataAnnotations;

namespace HomeServices.Api.Dtos;

public class RegisterDto
{
    [Required, StringLength(150)] public string FullName { get; set; } = "";
    [Required, EmailAddress, StringLength(256)] public string Email { get; set; } = "";
    [Required, MinLength(6)] public string Password { get; set; } = "";
    [Phone, StringLength(20)] public string? PhoneNumber { get; set; }
    [Required] public string Role { get; set; } = "Customer"; // Customer or Provider
}

public class LoginDto
{
    [Required, EmailAddress] public string Email { get; set; } = "";
    [Required] public string Password { get; set; } = "";
}

public record AuthResponseDto(string Token, DateTime ExpiresAt, int UserId, string FullName, string Role);
