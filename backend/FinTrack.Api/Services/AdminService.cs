using FinTrack.Api.Common;
using FinTrack.Api.Data;
using FinTrack.Api.DTOs.Admin;
using FinTrack.Api.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace FinTrack.Api.Services;

public class AdminService(AppDbContext db, IOptions<AccessSettings> accessOptions) : IAdminService
{
    private readonly AccessSettings _access = accessOptions.Value;

    public async Task<IReadOnlyList<AdminUserResponse>> GetUsersAsync(AccessStatus? status)
    {
        var query = db.Users.AsNoTracking();
        if (status is AccessStatus s)
            query = query.Where(u => u.Status == s);

        var users = await query
            .OrderByDescending(u => u.Status == AccessStatus.Pending) // pending requests first
            .ThenByDescending(u => u.CreatedAt)
            .ToListAsync();

        return users.Select(ToResponse).ToList();
    }

    public Task<int> GetPendingCountAsync() =>
        db.Users.CountAsync(u => u.Status == AccessStatus.Pending);

    public async Task<AdminUserResponse> ApproveAsync(int userId, int? days)
    {
        var user = await GetManageableUserAsync(userId);
        if (user.Status == AccessStatus.Approved)
            throw new BadRequestException("User is already approved. Use extend to add more days.");

        var now = DateTime.UtcNow;
        user.Status = AccessStatus.Approved;
        user.ApprovedAt = now;
        user.AccessExpiresAt = now.AddDays(ResolveDays(days));
        await db.SaveChangesAsync();
        return ToResponse(user);
    }

    public async Task<AdminUserResponse> ExtendAsync(int userId, int? days)
    {
        var user = await GetManageableUserAsync(userId);
        if (user.Status != AccessStatus.Approved)
            throw new BadRequestException("Only approved users can be extended. Approve the user first.");

        // Extend from today if access already ended, otherwise from the current end date.
        var now = DateTime.UtcNow;
        var start = user.AccessExpiresAt is DateTime end && end > now ? end : now;
        user.AccessExpiresAt = start.AddDays(ResolveDays(days));
        await db.SaveChangesAsync();
        return ToResponse(user);
    }

    public async Task<AdminUserResponse> RejectAsync(int userId)
    {
        var user = await GetManageableUserAsync(userId);
        if (user.Status != AccessStatus.Pending)
            throw new BadRequestException("Only pending requests can be rejected. Use revoke for approved users.");

        user.Status = AccessStatus.Rejected;
        await db.SaveChangesAsync();
        return ToResponse(user);
    }

    public async Task<AdminUserResponse> RevokeAsync(int userId)
    {
        var user = await GetManageableUserAsync(userId);
        if (user.Status != AccessStatus.Approved)
            throw new BadRequestException("Only approved users can be revoked.");

        user.Status = AccessStatus.Revoked;
        user.AccessExpiresAt = DateTime.UtcNow;
        await db.SaveChangesAsync();
        return ToResponse(user);
    }

    // The admin and the shared demo account are protected from these actions.
    private async Task<User> GetManageableUserAsync(int userId)
    {
        var user = await db.Users.FindAsync(userId)
            ?? throw new NotFoundException("User not found.");

        if (user.Role == UserRole.Admin)
            throw new BadRequestException("The administrator account cannot be changed here.");
        if (user.IsDemo)
            throw new BadRequestException("The demo account cannot be changed here.");

        return user;
    }

    private int ResolveDays(int? days)
    {
        var value = days ?? _access.DefaultAccessDays;
        if (value is < 1 or > 90)
            throw new BadRequestException("Days must be between 1 and 90.");
        return value;
    }

    private static AdminUserResponse ToResponse(User u) => new(
        u.Id, u.FullName, u.Email, u.Role.ToString(), u.Status.ToString(),
        u.RequestReason, u.CreatedAt, u.ApprovedAt, u.AccessExpiresAt,
        IsExpired: u.Role != UserRole.Admin && u.AccessExpiresAt is DateTime e && e <= DateTime.UtcNow,
        u.IsDemo);
}