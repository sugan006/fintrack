using System.ComponentModel.DataAnnotations;

namespace FinTrack.Api.DTOs.Auth;

public class RegisterRequest
{
    [Required, MaxLength(100)]
    public string FullName { get; set; } = string.Empty;

    [Required, EmailAddress, MaxLength(256)]
    public string Email { get; set; } = string.Empty;

    [Required, MinLength(8), MaxLength(100)]
    public string Password { get; set; } = string.Empty;

    // Why the person wants access, e.g. "Recruiter at XYZ". Shown to the admin.
    [MaxLength(300)]
    public string? RequestReason { get; set; }
}