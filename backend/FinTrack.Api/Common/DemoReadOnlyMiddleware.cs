using Microsoft.AspNetCore.Mvc;

namespace FinTrack.Api.Common;

// Blocks every change (POST, PUT, PATCH, DELETE) for the shared demo account.
// Reading data is allowed, and so are the auth endpoints (e.g. signing in again).
public class DemoReadOnlyMiddleware(RequestDelegate next)
{
    public async Task InvokeAsync(HttpContext context)
    {
        var isDemo = context.User.HasClaim("demo", "true");
        var method = context.Request.Method;
        var isRead = HttpMethods.IsGet(method) || HttpMethods.IsHead(method) || HttpMethods.IsOptions(method);
        var isAuthEndpoint = context.Request.Path.StartsWithSegments("/api/auth");

        if (isDemo && !isRead && !isAuthEndpoint)
        {
            context.Response.StatusCode = StatusCodes.Status403Forbidden;
            await context.Response.WriteAsJsonAsync(new ProblemDetails
            {
                Status = StatusCodes.Status403Forbidden,
                Title = "The Quick look demo is read-only. Request access to try everything."
            });
            return;
        }

        await next(context);
    }
}