using System.Security.Claims;
using FinTrack.Api.Common;
using FinTrack.Api.Data;
using FinTrack.Api.DTOs.Chat;
using FinTrack.Api.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace FinTrack.Api.Services.Chat;

// Who is asking: the demo account shares one user, so each Quick look login (token id) is its own session
public record ChatCaller(int UserId, bool IsDemo, string SessionId)
{
    public static ChatCaller From(ClaimsPrincipal user) => new(
        user.GetUserId(),
        user.HasClaim(c => c.Type == "demo"),
        user.FindFirst("jti")?.Value ?? "unknown");
}

public interface IChatService
{
    Task<ChatResponse> AskAsync(ChatCaller caller, string question, CancellationToken cancellationToken = default);
    Task<ChatUsageResponse> GetUsageAsync(ChatCaller caller, CancellationToken cancellationToken = default);
}

// Checks the daily limits, asks the AI what the question means, then answers from the database
public class ChatService(
    AppDbContext db,
    IChatQueryService queries,
    ChatIntentResolver resolver,
    IOptions<AiSettings> options,
    TimeProvider clock) : IChatService
{
    private readonly AiSettings _settings = options.Value;

    private record Limit(string Key, int Max, string Message);

    public async Task<ChatResponse> AskAsync(ChatCaller caller, string question, CancellationToken cancellationToken = default)
    {
        question = question.Trim();
        if (question.Length < 2) throw new BadRequestException("Type a question first.");

        var today = Today();
        var limits = LimitsFor(caller);

        // Load (or start) today's counters for every limit that applies
        var keys = limits.Select(l => l.Key).ToList();
        var usages = await db.ChatUsages
            .Where(u => u.Day == today && keys.Contains(u.Key))
            .ToDictionaryAsync(u => u.Key, cancellationToken);

        foreach (var limit in limits)
        {
            if (usages.TryGetValue(limit.Key, out var used) && used.Count >= limit.Max)
                throw new TooManyRequestsException(limit.Message);
        }

        if (!resolver.IsAvailable)
            return new ChatResponse("The AI assistant isn't set up on this server yet.", [], Remaining(limits, usages), limits[0].Max);

        // Count the question before calling the AI: the free quota is used even if the answer fails
        foreach (var key in keys)
        {
            if (!usages.TryGetValue(key, out var usage))
            {
                usage = new ChatUsage { Key = key, Day = today };
                db.ChatUsages.Add(usage);
                usages[key] = usage;
            }
            usage.Count++;
        }
        await db.SaveChangesAsync(cancellationToken);

        var context = await queries.BuildContextAsync(caller.UserId, question, today, cancellationToken);
        var intent = await resolver.ResolveAsync(context, cancellationToken);
        var answer = intent is null
            ? new ChatAnswer("Sorry, I couldn't work that out right now. Please try again in a moment.", [])
            : await queries.AnswerAsync(caller.UserId, intent, today, cancellationToken);

        return new ChatResponse(answer.Text, answer.Rows, Remaining(limits, usages), limits[0].Max);
    }

    public async Task<ChatUsageResponse> GetUsageAsync(ChatCaller caller, CancellationToken cancellationToken = default)
    {
        var today = Today();
        var limits = LimitsFor(caller);
        var keys = limits.Select(l => l.Key).ToList();
        var usages = await db.ChatUsages.AsNoTracking()
            .Where(u => u.Day == today && keys.Contains(u.Key))
            .ToDictionaryAsync(u => u.Key, cancellationToken);

        return new ChatUsageResponse(resolver.IsAvailable, Remaining(limits, usages), limits[0].Max);
    }

    // The first limit is the caller's own; the others are shared
    private List<Limit> LimitsFor(ChatCaller caller)
    {
        var settings = _settings.Limits;
        var limits = caller.IsDemo
            ? new List<Limit>
            {
                new($"demo-session:{caller.SessionId}", settings.DemoSessionDaily,
                    $"The Quick look demo allows {settings.DemoSessionDaily} questions. Request access to ask more."),
                new("demo-total", settings.DemoTotalDaily,
                    "The demo's questions for today are used up. Request access to ask more."),
            }
            : new List<Limit>
            {
                new($"user:{caller.UserId}", settings.UserDaily,
                    $"You've used all {settings.UserDaily} questions for today. Try again tomorrow."),
            };
        limits.Add(new("global", settings.GlobalDaily, "The AI assistant has reached its daily limit. Please try again tomorrow."));
        return limits;
    }

    private static int Remaining(List<Limit> limits, Dictionary<string, ChatUsage> usages) =>
        Math.Max(0, limits.Min(l => l.Max - (usages.TryGetValue(l.Key, out var u) ? u.Count : 0)));

    // "Today" in the app's time zone (Sri Lanka by default), so "this month" and the daily reset match the user's day
    private DateOnly Today()
    {
        TimeZoneInfo zone;
        try
        {
            zone = TimeZoneInfo.FindSystemTimeZoneById(_settings.TimeZone);
        }
        catch (Exception ex) when (ex is TimeZoneNotFoundException or InvalidTimeZoneException)
        {
            zone = TimeZoneInfo.Utc;
        }
        return DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(clock.GetUtcNow(), zone).DateTime);
    }
}