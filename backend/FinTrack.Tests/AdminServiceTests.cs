using FinTrack.Api.Common;
using FinTrack.Api.Entities;
using FinTrack.Api.Services;
using Microsoft.Extensions.Options;

namespace FinTrack.Tests;

public class AdminServiceTests
{
    private static AdminService CreateService(FinTrack.Api.Data.AppDbContext db) =>
        new(db, Options.Create(new AccessSettings { DefaultAccessDays = 7 }));

    private static User AddUser(FinTrack.Api.Data.AppDbContext db, AccessStatus status,
        UserRole role = UserRole.User, bool isDemo = false, DateTime? expiresAt = null)
    {
        var user = new User
        {
            FullName = "Applicant", Email = $"{Guid.NewGuid():N}@test.com", PasswordHash = "x",
            Status = status, Role = role, IsDemo = isDemo, AccessExpiresAt = expiresAt
        };
        db.Users.Add(user);
        db.SaveChanges();
        return user;
    }

    [Fact]
    public async Task Approve_uses_default_days_when_none_given()
    {
        using var db = TestDb.Create();
        var user = AddUser(db, AccessStatus.Pending);

        var result = await CreateService(db).ApproveAsync(user.Id, null);

        Assert.Equal("Approved", result.Status);
        Assert.InRange(result.AccessExpiresAt!.Value, DateTime.UtcNow.AddDays(6.9), DateTime.UtcNow.AddDays(7.1));
    }

    [Fact]
    public async Task Extend_adds_days_to_current_end_date()
    {
        using var db = TestDb.Create();
        var end = DateTime.UtcNow.AddDays(2);
        var user = AddUser(db, AccessStatus.Approved, expiresAt: end);

        var result = await CreateService(db).ExtendAsync(user.Id, 5);

        Assert.Equal(end.AddDays(5), result.AccessExpiresAt);
    }

    [Fact]
    public async Task Extend_expired_user_starts_from_today()
    {
        using var db = TestDb.Create();
        var user = AddUser(db, AccessStatus.Approved, expiresAt: DateTime.UtcNow.AddDays(-3));

        var result = await CreateService(db).ExtendAsync(user.Id, 7);

        Assert.InRange(result.AccessExpiresAt!.Value, DateTime.UtcNow.AddDays(6.9), DateTime.UtcNow.AddDays(7.1));
        Assert.False(result.IsExpired);
    }

    [Fact]
    public async Task Reject_only_works_for_pending_users()
    {
        using var db = TestDb.Create();
        var service = CreateService(db);
        var pending = AddUser(db, AccessStatus.Pending);
        var approved = AddUser(db, AccessStatus.Approved);

        Assert.Equal("Rejected", (await service.RejectAsync(pending.Id)).Status);
        await Assert.ThrowsAsync<BadRequestException>(() => service.RejectAsync(approved.Id));
    }

    [Fact]
    public async Task Revoke_ends_access_immediately()
    {
        using var db = TestDb.Create();
        var user = AddUser(db, AccessStatus.Approved, expiresAt: DateTime.UtcNow.AddDays(5));

        var result = await CreateService(db).RevokeAsync(user.Id);

        Assert.Equal("Revoked", result.Status);
        Assert.True(result.AccessExpiresAt <= DateTime.UtcNow);
    }

    [Fact]
    public async Task Admin_and_demo_accounts_cannot_be_changed()
    {
        using var db = TestDb.Create();
        var service = CreateService(db);
        var admin = AddUser(db, AccessStatus.Approved, role: UserRole.Admin);
        var demo = AddUser(db, AccessStatus.Approved, isDemo: true);

        await Assert.ThrowsAsync<BadRequestException>(() => service.RevokeAsync(admin.Id));
        await Assert.ThrowsAsync<BadRequestException>(() => service.RevokeAsync(demo.Id));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(91)]
    public async Task Days_outside_1_to_90_are_rejected(int days)
    {
        using var db = TestDb.Create();
        var user = AddUser(db, AccessStatus.Pending);

        await Assert.ThrowsAsync<BadRequestException>(() => CreateService(db).ApproveAsync(user.Id, days));
    }

    [Fact]
    public async Task Pending_count_and_filter_work()
    {
        using var db = TestDb.Create();
        var service = CreateService(db);
        AddUser(db, AccessStatus.Pending);
        AddUser(db, AccessStatus.Pending);
        AddUser(db, AccessStatus.Approved);

        // TestDb seeds 2 users with the default status (Pending), so expect 2 + 2.
        Assert.Equal(4, await service.GetPendingCountAsync());
        Assert.All(await service.GetUsersAsync(AccessStatus.Approved), u => Assert.Equal("Approved", u.Status));
    }
}