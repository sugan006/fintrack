using FinTrack.Api.Services.Chat;
using Microsoft.Extensions.Logging.Abstractions;

namespace FinTrack.Tests;

public class ChatIntentResolverTests
{
    private static readonly ChatContext Context = new("q", new DateOnly(2026, 12, 12), [], []);
    private static readonly ChatIntent Balance = new(ChatIntentType.Balance);

    private static ChatIntentResolver Create(params IChatIntentProvider[] providers) =>
        new(providers, NullLogger<ChatIntentResolver>.Instance);

    [Fact]
    public async Task FirstProviderAnswers_SecondIsNotCalled()
    {
        var first = new FakeChatIntentProvider(Balance, "First");
        var second = new FakeChatIntentProvider(new ChatIntent(ChatIntentType.TopExpenses), "Second");

        var intent = await Create(first, second).ResolveAsync(Context);

        Assert.Equal(Balance, intent);
        Assert.Equal(0, second.Calls);
    }

    [Fact]
    public async Task FirstProviderFails_FallsBackToSecond()
    {
        var first = new FakeChatIntentProvider(null, "First");
        var second = new FakeChatIntentProvider(Balance, "Second");

        var intent = await Create(first, second).ResolveAsync(Context);

        Assert.Equal(Balance, intent);
        Assert.Equal(1, first.Calls);
    }

    [Fact]
    public async Task AllProvidersFail_ReturnsNull()
    {
        var intent = await Create(new FakeChatIntentProvider(null), new FakeChatIntentProvider(null)).ResolveAsync(Context);

        Assert.Null(intent);
    }

    [Fact]
    public void NoProviders_IsNotAvailable()
    {
        Assert.False(Create().IsAvailable);
        Assert.True(Create(new FakeChatIntentProvider(Balance)).IsAvailable);
    }
}