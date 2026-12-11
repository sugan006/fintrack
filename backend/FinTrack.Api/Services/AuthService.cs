using System.Security.Claims;
using System.Text;
using FinTrack.Api.Common;
using FinTrack.Api.Data;
using FinTrack.Api.DTOs.Auth;
using FinTrack.Api.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace FinTrack.Api.Services;

public class AuthService(
    AppDbContext db,
    IOptions<JwtSettings> jwtOptions,
    IOptions<AccessSettings> accessOptions,
    INotifier notifier) : IAuthService
{
    private readonly JwtSettings _jwt = jwtOptions.Value;
    private readonly AccessSettings _access = accessOptions.Value;

    public async Task<RegisterResponse?> RegisterAsync(RegisterRequest request)
    {
        var email = NormalizeEmail(request.Email);

        if (await db.Users.AnyAsync(u => u.Email == email))
            return null; // email already registered

        var user = new User
        {
            FullName = request.FullName.Trim(),
            Email = email,
            PasswordHash = BCrypt.Net.BCrypt.HashPassword(request.Password),
            RequestReason = string.IsNullOrWhiteSpace(request.RequestReason) ? null : request.RequestReason.Trim()
        };

        if (IsAdminEmail(email))
            MakeAdmin(user);

        db.Users.Add(user);
        await db.SaveChangesAsync();

        if (user.Role == UserRole.Admin)
            return new RegisterResponse(false, "Welcome! You are signed in as the administrator.", CreateAuthResponse(user));

        await notifier.NotifyAccessRequestAsync(user);
        return new RegisterResponse(true,
            "Thanks! Your access request has been sent. You can log in once it is approved.", null);
    }

    public async Task<AuthResponse?> LoginAsync(LoginRequest request)
    {
        var email = NormalizeEmail(request.Email);
        var user = await db.Users.SingleOrDefaultAsync(u => u.Email == email);

        // Same result for unknown email and wrong password,
        // so attackers can't find out which emails are registered.
        // The password is checked BEFORE the status, so the status is never revealed without it.
        if (user is null || !BCrypt.Net.BCrypt.Verify(request.Password, user.PasswordHash))
            return null;

        // The configured admin email is promoted on login too (covers accounts created earlier).
        if (IsAdminEmail(email) && user.Role != UserRole.Admin)
        {
            MakeAdmin(user);
            await db.SaveChangesAsync();
        }

        EnsureCanSignIn(user);
        return CreateAuthResponse(user);
    }

    public async Task<AuthResponse> DemoLoginAsync()
    {
        var demo = await db.Users.FirstOrDefaultAsync(u => u.IsDemo && u.Status == AccessStatus.Approved)
            ?? throw new NotFoundException("The demo is not available right now.");

        return CreateAuthResponse(demo); // adds the "demo" claim because IsDemo is true
    }

    private static void EnsureCanSignIn(User user)
    {
        if (user.Role == UserRole.Admin)
            return; // the admin never expires

        switch (user.Status)
        {
            case AccessStatus.Pending:
                throw new ForbiddenException("Your access request is waiting for approval.");
            case AccessStatus.Rejected:
                throw new ForbiddenException("Your access request was not approved.");
            case AccessStatus.Revoked:
                throw new ForbiddenException("Your access has been revoked.");
        }

        if (user.AccessExpiresAt is DateTime expiresAt && expiresAt <= DateTime.UtcNow)
            throw new ForbiddenException("Your access has expired. Please contact the administrator to extend it.");
    }

    private bool IsAdminEmail(string email) =>
        !string.IsNullOrWhiteSpace(_access.AdminEmail) &&
        string.Equals(email, NormalizeEmail(_access.AdminEmail), StringComparison.Ordinal);

    private static void MakeAdmin(User user)
    {
        user.Role = UserRole.Admin;
        user.Status = AccessStatus.Approved;
        user.ApprovedAt ??= DateTime.UtcNow;
        user.AccessExpiresAt = null;
    }

    private static string NormalizeEmail(string email) => email.Trim().ToLowerInvariant();

    private AuthResponse CreateAuthResponse(User user)
    {
        // The token never outlives the user's access.
        var expiresAt = DateTime.UtcNow.AddMinutes(_jwt.ExpiryMinutes);
        if (user.AccessExpiresAt is DateTime accessEnd && accessEnd < expiresAt)
            expiresAt = accessEnd;

        var claims = new List<Claim>
        {
            new(JwtRegisteredClaimNames.Sub, user.Id.ToString()),
            new(JwtRegisteredClaimNames.Email, user.Email),
            new(JwtRegisteredClaimNames.Name, user.FullName),
            new(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString()),
            new("role", user.Role.ToString())
        };
        if (user.IsDemo)
            claims.Add(new Claim("demo", "true"));

        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_jwt.Key));
        var descriptor = new SecurityTokenDescriptor
        {
            Subject = new ClaimsIdentity(claims),
            Expires = expiresAt,
            Issuer = _jwt.Issuer,
            Audience = _jwt.Audience,
            SigningCredentials = new SigningCredentials(key, SecurityAlgorithms.HmacSha256)
        };

        var token = new JsonWebTokenHandler().CreateToken(descriptor);
        return new AuthResponse(token, expiresAt, user.Id, user.FullName, user.Email,
            user.Role.ToString(), user.AccessExpiresAt);
    }
}