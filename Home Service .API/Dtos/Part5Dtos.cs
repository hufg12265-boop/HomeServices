using System.ComponentModel.DataAnnotations;

namespace HomeServices.Api.Dtos;

public class AssistantRequestDto
{
    [Required, StringLength(500, MinimumLength = 2)] public string Message { get; set; } = "";
}

public class ForgotPasswordDto
{
    [Required, EmailAddress] public string Email { get; set; } = "";
}

public class ResetPasswordDto
{
    [Required, EmailAddress] public string Email { get; set; } = "";
    [Required, StringLength(6, MinimumLength = 6)] public string Code { get; set; } = "";
    [Required, MinLength(6)] public string NewPassword { get; set; } = "";
}
