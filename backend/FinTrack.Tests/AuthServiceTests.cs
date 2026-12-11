using FinTrack.Api.Common;
using FinTrack.Api.DTOs.Auth;
using FinTrack.Api.Entities;
using FinTrack.Api.Services;
using Microsoft.Extensions.Options;

namespace FinTrack.Tests;

public class AuthServiceTests
{
    private const string AdminEmail = "admin@test.com";
    private const string Password = "Password123!";

    private static AuthService CreateService(FinTrack.Api.Data.AppDbContext db, FakeNotifier? notifier = null) => new(
        db,
        Options.Create(new JwtSettings { Issuer = "test", Audience = "test", Key = new string('k', 48), ExpiryMinutes = 60 }),
        Options.Create(new AccessSettings { AdminEmail = AdminEmail, DefaultAccessDays = 7 }),
        notifier ?? new FakeNotifier());

    private static RegisterRequest Register(string email) =>
        new() { FullName = "Test User", Email = email, Password = Password, RequestReason = "Recruiter" };

    private static LoginRequest Login(string email, string password = Password) =>
        new() { Email = email, Password = password };

    [Fact]
    public async Task Register_normal_user_is_pending_and_gets_no_token()
    {
        using var db = TestDb.Create();
        var result = await CreateService(db).RegisterAsync(Register("new@test.com"));

        Assert.NotNull(result);
        Assert.True(result.PendingApproval);
        Assert.Null(result.Auth);
        var user = db.Users.Single(u => u.Email == "new@test.com");
        Assert.Equal(AccessStatus.Pending, user.Status);
        Assert.Equal("Recruiter", user.RequestReason);
    }

    [Fact]
    public async Task Register_admin_email_becomes_admin_and_is_signed_in()
    {
        using var db = TestDb.Create();
        var result = await CreateService(db).RegisterAsync(Register("ADMIN@test.com "));

        Assert.NotNull(result?.Auth);
        Assert.False(result.PendingApproval);
        Assert.Equal("Admin", result.Auth.Role);
        Assert.Null(result.Auth.AccessExpiresAt);
    }

    [Fact]
    public async Task Login_pending_user_is_forbidden()
    {
        using var db = TestDb.Create();
        var service = CreateService(db);
        await service.RegisterAsync(Register("new@test.com"));

        await Assert.ThrowsAsync<ForbiddenException>(() => service.LoginAsync(Login("new@test.com")));
    }

    [Fact]
    public async Task Login_with_wrong_password_returns_null_without_revealing_status()
    {
        using var db = TestDb.Create();
        var service = CreateService(db);
        await service.RegisterAsync(Register("new@test.com"));

        Assert.Null(await service.LoginAsync(Login("new@test.com", "wrong-password")));
    }

    [Theory]
    [InlineData(AccessStatus.Rejected)]
    [InlineData(AccessStatus.Revoked)]
    public async Task Login_rejected_or_revoked_user_is_forbidden(AccessStatus status)
    {
        using var db = TestDb.Create();
        var service = CreateService(db);
        await service.RegisterAsync(Register("new@test.com"));
        db.Users.Single(u => u.Email == "new@test.com").Status = status;
        db.SaveChanges();

        await Assert.ThrowsAsync<ForbiddenException>(() => service.LoginAsync(Login("new@test.com")));
    }

    [Fact]
    public async Task Login_approved_user_gets_token_that_ends_with_access()
    {
        using var db = TestDb.Create();
        var service = CreateService(db);
        await service.RegisterAsync(Register("new@test.com"));
        var user = db.Users.Single(u => u.Email == "new@test.com");
        user.Status = AccessStatus.Approved;
        user.AccessExpiresAt = DateTime.UtcNow.AddMinutes(10); // ends before the 60-minute token
        db.SaveChanges();

        var result = await service.LoginAsync(Login("new@test.com"));

        Assert.NotNull(result);
        Assert.Equal("User", result.Role);
        Assert.True(result.ExpiresAt <= user.AccessExpiresAt);
    }

    [Fact]
    public async Task Login_expired_user_is_forbidden()
    {
        using var db = TestDb.Create();
        var service = CreateService(db);
        await service.RegisterAsync(Register("new@test.com"));
        var user = db.Users.Single(u => u.Email == "new@test.com");
        user.Status = AccessStatus.Approved;
        user.AccessExpiresAt = DateTime.UtcNow.AddMinutes(-1);
        db.SaveChanges();

        await Assert.ThrowsAsync<ForbiddenException>(() => service.LoginAsync(Login("new@test.com")));
    }

    [Fact]
    public async Task Existing_account_with_admin_email_is_promoted_on_login()
    {
        using var db = TestDb.Create();
        db.Users.Add(new User
        {
            FullName = "Owner", Email = AdminEmail, Status = AccessStatus.Pending,
            PasswordHash = BCrypt.Net.BCrypt.HashPassword(Password)
        });
        db.SaveChanges();

        var result = await CreateService(db).LoginAsync(Login(AdminEmail));

        Assert.Equal("Admin", result?.Role);
        Assert.Equal(AccessStatus.Approved, db.Users.Single(u => u.Email == AdminEmail).Status);
    }

    [Fact]
    public async Task Pending_registration_notifies_the_admin()
    {
        using var db = TestDb.Create();
        var notifier = new FakeNotifier();

        await CreateService(db, notifier).RegisterAsync(Register("new@test.com"));

        var alert = Assert.Single(notifier.AccessRequests);
        Assert.Equal("new@test.com", alert.Email);
    }

    [Fact]
    public async Task Admin_registration_does_not_send_an_alert()
    {
        using var db = TestDb.Create();
        var notifier = new FakeNotifier();

        await CreateService(db, notifier).RegisterAsync(Register(AdminEmail));

        Assert.Empty(notifier.AccessRequests);
    }
}