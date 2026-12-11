using FinTrack.Api.Data;
using FinTrack.Api.Entities;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace FinTrack.Api.Common;

// A JWT stays valid until it expires, so check the user's access on every request.
// This makes Revoke (and the access expiry) take effect immediately, not at the next login.
public class AccessCheckMiddleware(RequestDelegate next)
{
    private static readonly string[] SkippedPaths = ["/api/auth/login", "/api/auth/register", "/api/auth/demo"];

    public async Task InvokeAsync(HttpContext context, AppDbContext db)
    {
        if (context.User.Identity?.IsAuthenticated != true ||
            SkippedPaths.Any(path => context.Request.Path.StartsWithSegments(path)))
        {
            await next(context);
            return;
        }

        var userId = context.User.GetUserId();
        var access = await db.Users.AsNoTracking()
            .Where(u => u.Id == userId)
            .Select(u => new { u.Status, u.AccessExpiresAt })
            .FirstOrDefaultAsync(context.RequestAborted);

        string? reason = access switch
        {
            null => "Your session is no longer valid. Please log in again.",
            { Status: AccessStatus.Pending } => "Your access request is waiting for approval.",
            { Status: AccessStatus.Rejected } => "Your access request was not approved.",
            { Status: AccessStatus.Revoked } => "Your access has been revoked.",
            { AccessExpiresAt: { } expires } when expires <= DateTime.UtcNow =>
                "Your access has expired. Request access again if you need more time.",
            _ => null
        };

        if (reason is null)
        {
            await next(context);
            return;
        }

        // 401 makes the frontend clear the token and go to the login page
        context.Response.StatusCode = StatusCodes.Status401Unauthorized;
        await context.Response.WriteAsJsonAsync(new ProblemDetails
        {
            Title = reason,
            Status = StatusCodes.Status401Unauthorized
        });
    }
}