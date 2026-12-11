using FinTrack.Api.DTOs.Auth;

namespace FinTrack.Api.Services;

public interface IAuthService
{
    // Returns null if the email is already registered.
    Task<RegisterResponse?> RegisterAsync(RegisterRequest request);

    // Returns null for a wrong email or password.
    // Throws ForbiddenException if the account is pending, rejected, revoked or expired.
    Task<AuthResponse?> LoginAsync(LoginRequest request);

    // Signs in to the shared read-only demo account (no password).
    Task<AuthResponse> DemoLoginAsync();
}