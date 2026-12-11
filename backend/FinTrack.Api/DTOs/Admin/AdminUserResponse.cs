namespace FinTrack.Api.DTOs.Admin;

public record AdminUserResponse(
    int Id, string FullName, string Email, string Role, string Status,
    string? RequestReason, DateTime CreatedAt, DateTime? ApprovedAt,
    DateTime? AccessExpiresAt, bool IsExpired, bool IsDemo);