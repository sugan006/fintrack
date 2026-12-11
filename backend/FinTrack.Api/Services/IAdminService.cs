using FinTrack.Api.DTOs.Admin;
using FinTrack.Api.Entities;

namespace FinTrack.Api.Services;

public interface IAdminService
{
    Task<IReadOnlyList<AdminUserResponse>> GetUsersAsync(AccessStatus? status);
    Task<int> GetPendingCountAsync();
    Task<AdminUserResponse> ApproveAsync(int userId, int? days);
    Task<AdminUserResponse> ExtendAsync(int userId, int? days);
    Task<AdminUserResponse> RejectAsync(int userId);
    Task<AdminUserResponse> RevokeAsync(int userId);
}