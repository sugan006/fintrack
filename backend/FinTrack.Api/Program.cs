using System.Text;
using System.Text.Json.Serialization;
using FinTrack.Api.Common;
using FinTrack.Api.Data;
using FinTrack.Api.Services;
using FinTrack.Api.Services.Chat;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Scalar.AspNetCore;
using System.Threading.RateLimiting;

// Store DateTime values as "timestamp without time zone", the same way SQL Server did.
// Without this, Npgsql rejects dates that are not marked as UTC (e.g. "2026-12-07" from the frontend).
AppContext.SetSwitch("Npgsql.EnableLegacyTimestampBehavior", true);

var builder = WebApplication.CreateBuilder(args);

// Database (PostgreSQL)
builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseNpgsql(builder.Configuration.GetConnectionString("DefaultConnection")));

// JWT authentication
builder.Services.Configure<JwtSettings>(builder.Configuration.GetSection("Jwt"));
builder.Services.Configure<AccessSettings>(builder.Configuration.GetSection("Access"));
// Admin alerts: Telegram when configured, otherwise a no-op (local development, CI).
builder.Services.Configure<TelegramSettings>(builder.Configuration.GetSection("Telegram"));
builder.Services.Configure<AiSettings>(builder.Configuration.GetSection("Ai"));
// AI chat providers: each one is registered only when its API key and model are set.
// Order matters: Gemini first, then Groq as the fallback.
var aiSettings = builder.Configuration.GetSection("Ai").Get<AiSettings>() ?? new AiSettings();
if (aiSettings.Gemini.IsConfigured)
{
    builder.Services.AddHttpClient<GeminiIntentProvider>(client =>
    {
        client.BaseAddress = new Uri(GeminiIntentProvider.BaseUrl);
        client.Timeout = TimeSpan.FromSeconds(10);
    }).RemoveAllLoggers(); // keeps request details out of the logs
    builder.Services.AddTransient<IChatIntentProvider>(sp => sp.GetRequiredService<GeminiIntentProvider>());
}
if (aiSettings.Groq.IsConfigured)
{
    builder.Services.AddHttpClient<GroqIntentProvider>(client =>
    {
        client.BaseAddress = new Uri(GroqIntentProvider.BaseUrl);
        client.Timeout = TimeSpan.FromSeconds(10);
    }).RemoveAllLoggers();
    builder.Services.AddTransient<IChatIntentProvider>(sp => sp.GetRequiredService<GroqIntentProvider>());
}
builder.Services.AddScoped<ChatIntentResolver>();
var telegram = builder.Configuration.GetSection("Telegram").Get<TelegramSettings>() ?? new TelegramSettings();
if (telegram.IsConfigured)
{
    builder.Services.AddHttpClient<INotifier, TelegramNotifier>(c => c.Timeout = TimeSpan.FromSeconds(5))
        .RemoveAllLoggers(); // the default HTTP logs include the URL, which contains the bot token
}
else
{
    builder.Services.AddSingleton<INotifier, NoOpNotifier>();
}
var jwt = builder.Configuration.GetSection("Jwt").Get<JwtSettings>()
    ?? throw new InvalidOperationException("Jwt settings are missing.");

if (string.IsNullOrWhiteSpace(jwt.Key) || jwt.Key.Length < 32)
    throw new InvalidOperationException("Jwt:Key must be at least 32 characters. Set it with dotnet user-secrets.");

builder.Services
    .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.MapInboundClaims = false; // keep claim names like "sub" and "email" as they are
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = jwt.Issuer,
            ValidateAudience = true,
            ValidAudience = jwt.Audience,
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwt.Key)),
            ClockSkew = TimeSpan.FromMinutes(1),
            RoleClaimType = "role",   // lets [Authorize(Roles = "Admin")] read our "role" claim
            NameClaimType = "name"
        };
    });
builder.Services.AddAuthorization();

// Application services
builder.Services.AddScoped<IAuthService, AuthService>();
builder.Services.AddScoped<IAccountService, AccountService>();
builder.Services.AddScoped<ITransactionService, TransactionService>();
builder.Services.AddScoped<ITransferService, TransferService>();
builder.Services.AddScoped<IDashboardService, DashboardService>();
builder.Services.AddScoped<IAdminService, AdminService>();
builder.Services.AddScoped<IChatQueryService, ChatQueryService>();
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddScoped<IChatService, ChatService>();
builder.Services.AddExceptionHandler<GlobalExceptionHandler>();
builder.Services.AddProblemDetails();

// Controllers and API docs
builder.Services.AddControllers()
    .AddJsonOptions(o => o.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter()));
builder.Services.AddOpenApi(options =>
{
    options.AddDocumentTransformer<BearerSecuritySchemeTransformer>();
    options.AddOperationTransformer<BearerOperationTransformer>();
});

// CORS for the Next.js frontend
var allowedOrigins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>()
    ?? ["http://localhost:3000"];

builder.Services.AddCors(options =>
    options.AddPolicy("Frontend", policy =>
        policy.WithOrigins(allowedOrigins)
              .AllowAnyHeader()
              .AllowAnyMethod()));

// Limits the public demo login so it can't be abused.
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.AddFixedWindowLimiter("demo-login", limiter =>
    {
        limiter.PermitLimit = 30;
        limiter.Window = TimeSpan.FromMinutes(1);
    });
    // AI chat: a few questions per minute per user (the daily limits are in ChatService)
    options.AddPolicy("chat", httpContext => RateLimitPartition.GetFixedWindowLimiter(
        httpContext.User.FindFirst("sub")?.Value ?? httpContext.Connection.RemoteIpAddress?.ToString() ?? "anonymous",
        _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = aiSettings.Limits.PerMinute,
            Window = TimeSpan.FromMinutes(1),
            QueueLimit = 0,
        }));
});

var app = builder.Build();

// Render's free tier has no shell for "dotnet ef database update",
// so the app applies pending migrations itself when this setting is true.
if (app.Configuration.GetValue<bool>("Database:MigrateOnStartup"))
{
    using var scope = app.Services.CreateScope();
    scope.ServiceProvider.GetRequiredService<AppDbContext>().Database.Migrate();
}

// Creates or refreshes the read-only "Quick look" demo data.
if (app.Configuration.GetValue("Demo:Enabled", true))
{
    using var scope = app.Services.CreateScope();
    await DemoDataSeeder.SeedAsync(scope.ServiceProvider.GetRequiredService<AppDbContext>());
}

app.UseExceptionHandler();

// API docs are public so reviewers can try the API
app.MapOpenApi();
app.MapScalarApiReference();

// Health check (used by Render)
app.MapGet("/", () => Results.Ok(new { status = "FinTrack API is running" }));
app.MapGet("/api/health", () => Results.Ok(new { status = "ok" }));

app.UseCors("Frontend");
app.UseRateLimiter();

// In production, HTTPS is handled by the hosting platform in front of the app, so only redirect locally
if (!app.Environment.IsProduction())
{
    app.UseHttpsRedirection();
}
app.UseAuthentication();
app.UseMiddleware<AccessCheckMiddleware>();
app.UseMiddleware<DemoReadOnlyMiddleware>(); // after authentication, so it can see the "demo" claim
app.UseRateLimiter();
app.UseAuthorization();
app.MapControllers();

app.Run();