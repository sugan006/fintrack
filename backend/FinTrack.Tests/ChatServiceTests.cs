using FinTrack.Api.Common;
using FinTrack.Api.Data;
using FinTrack.Api.Services.Chat;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace FinTrack.Tests;

public class ChatServiceTests
{
    private readonly AppDbContext _db = TestDb.Create();
    private readonly FixedClock _clock = new(new DateTimeOffset(2026, 12, 12, 6, 0, 0, TimeSpan.Zero));
    private readonly AiSettings _settings = new();
    private readonly FakeChatIntentProvider _balance = new(new ChatIntent(ChatIntentType.Balance));

    private static readonly ChatCaller User1 = new(1, false, "token-1");
    private static ChatCaller Demo(string session) => new(2, true, session);

    private ChatService Create(params IChatIntentProvider[] providers) => new(
        _db, new ChatQueryService(_db),
        new ChatIntentResolver(providers, NullLogger<ChatIntentResolver>.Instance),
        Options.Create(_settings), _clock);

    [Fact]
    public async Task Ask_AnswersFromDatabase_AndCountsTheQuestion()
    {
        TestDb.AddAccount(_db, 1, "Cash", 5000m);

        var response = await Create(_balance).AskAsync(User1, "What's my balance?");

        Assert.Equal("Your total balance is LKR 5,000.00.", response.Text);
        Assert.Equal(19, response.Remaining);
        Assert.Equal(20, response.DailyLimit);
    }

    [Fact]
    public async Task Ask_UsesTheSriLankaDate()
    {
        _clock.Now = new DateTimeOffset(2026, 11, 30, 20, 0, 0, TimeSpan.Zero); // 1:30 AM on 1 Dec in Colombo

        await Create(_balance).AskAsync(User1, "What's my balance?");

        Assert.Equal(new DateOnly(2026, 12, 1), _balance.LastContext!.Today);
    }

    [Fact]
    public async Task Ask_UserDailyLimit_IsEnforced()
    {
        _settings.Limits.UserDaily = 2;
        var service = Create(_balance);
        await service.AskAsync(User1, "q1");
        await service.AskAsync(User1, "q2");

        var error = await Assert.ThrowsAsync<TooManyRequestsException>(() => service.AskAsync(User1, "q3"));
        Assert.Contains("all 2 questions", error.Message);
    }

    [Fact]
    public async Task Ask_DemoSessions_HaveTheirOwnAndASharedLimit()
    {
        _settings.Limits.DemoSessionDaily = 1;
        _settings.Limits.DemoTotalDaily = 2;
        var service = Create(_balance);

        await service.AskAsync(Demo("A"), "Balance?");
        await Assert.ThrowsAsync<TooManyRequestsException>(() => service.AskAsync(Demo("A"), "Balance?")); // session A used up
        await service.AskAsync(Demo("B"), "Balance?");                                                     // a new session works

        var error = await Assert.ThrowsAsync<TooManyRequestsException>(() => service.AskAsync(Demo("C"), "Balance?"));
        Assert.Contains("demo's questions for today", error.Message);                               // shared demo total used up
    }

    [Fact]
    public async Task Ask_GlobalLimit_AppliesToEveryone()
    {
        _settings.Limits.GlobalDaily = 1;
        var service = Create(_balance);
        await service.AskAsync(User1, "Balance?");

        var error = await Assert.ThrowsAsync<TooManyRequestsException>(() => service.AskAsync(new ChatCaller(2, false, "token-2"), "Balance?"));
        Assert.Contains("daily limit", error.Message);
    }

    [Fact]
    public async Task Ask_LimitResetsTheNextDay()
    {
        _settings.Limits.UserDaily = 1;
        var service = Create(_balance);
        await service.AskAsync(User1, "Balance?");

        _clock.Now = _clock.Now.AddDays(1);

        var response = await service.AskAsync(User1, "Balance?");
        Assert.Equal(0, response.Remaining);
    }

    [Fact]
    public async Task Ask_AiFails_SaysSorry_ButStillCounts()
    {
        var response = await Create(new FakeChatIntentProvider(null)).AskAsync(User1, "Balance?");

        Assert.StartsWith("Sorry", response.Text);
        Assert.Equal(19, response.Remaining);
    }

    [Fact]
    public async Task Ask_NoAiConfigured_DoesNotCount()
    {
        var response = await Create().AskAsync(User1, "Balance?");

        Assert.Equal("The AI assistant isn't set up on this server yet.", response.Text);
        Assert.Equal(20, response.Remaining);
        Assert.Empty(_db.ChatUsages);
    }

    [Fact]
    public async Task GetUsage_ShowsQuestionsLeft()
    {
        var service = Create(_balance);
        await service.AskAsync(User1, "Balance?");

        var mine = await service.GetUsageAsync(User1);
        var demo = await service.GetUsageAsync(Demo("Z"));

        Assert.True(mine.Available);
        Assert.Equal(19, mine.Remaining);
        Assert.Equal(3, demo.DailyLimit);
        Assert.Equal(3, demo.Remaining);
    }
}