using FinTrack.Api.Common;
using FinTrack.Api.Services.Chat;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace FinTrack.Tests;

public class GroqIntentProviderTests
{
    [Fact]
    public async Task Parse_ReadsMessageContent_AndSendsBearerKey()
    {
        var handler = new StubHttpHandler(_ => StubHttpHandler.Json(
            """{"choices":[{"message":{"content":"{\"intent\":\"top_expenses\",\"limit\":3}"}}]}"""));
        var provider = new GroqIntentProvider(
            new HttpClient(handler) { BaseAddress = new Uri(GroqIntentProvider.BaseUrl) },
            Options.Create(new AiSettings { Groq = new() { ApiKey = "groq-key", Model = "groq-test" } }),
            NullLogger<GroqIntentProvider>.Instance);

        var intent = await provider.ParseAsync(new ChatContext("Top 3 expenses", new DateOnly(2026, 12, 12), [], []));

        Assert.Equal(ChatIntentType.TopExpenses, intent?.Intent);
        Assert.Equal(3, intent?.Limit);
        Assert.Equal("Bearer groq-key", handler.LastRequest!.Headers.Authorization!.ToString());
    }
}