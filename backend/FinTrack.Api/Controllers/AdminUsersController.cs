using FinTrack.Api.DTOs.Admin;
using FinTrack.Api.Entities;
using FinTrack.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FinTrack.Api.Controllers;

[ApiController]
[Route("api/admin/users")]
[Authorize(Roles = "Admin")]
public class AdminUsersController(IAdminService adminService) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<AdminUserResponse>>> GetUsers([FromQuery] AccessStatus? status) =>
        Ok(await adminService.GetUsersAsync(status));

    [HttpGet("pending-count")]
    public async Task<ActionResult<int>> GetPendingCount() =>
        Ok(await adminService.GetPendingCountAsync());

    [HttpPost("{id:int}/approve")]
    public async Task<ActionResult<AdminUserResponse>> Approve(int id, AccessDaysRequest? request) =>
        Ok(await adminService.ApproveAsync(id, request?.Days));

    [HttpPost("{id:int}/extend")]
    public async Task<ActionResult<AdminUserResponse>> Extend(int id, AccessDaysRequest? request) =>
        Ok(await adminService.ExtendAsync(id, request?.Days));

    [HttpPost("{id:int}/reject")]
    public async Task<ActionResult<AdminUserResponse>> Reject(int id) =>
        Ok(await adminService.RejectAsync(id));

    [HttpPost("{id:int}/revoke")]
    public async Task<ActionResult<AdminUserResponse>> Revoke(int id) =>
        Ok(await adminService.RevokeAsync(id));
}