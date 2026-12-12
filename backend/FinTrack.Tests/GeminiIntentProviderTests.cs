using System.Net;
using System.Text.Json;
using FinTrack.Api.Common;
using FinTrack.Api.Services.Chat;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace FinTrack.Tests;

public class GeminiIntentProviderTests
{
    private static readonly ChatContext Context =
        new("What's my balance?", new DateOnly(2026, 12, 12), ["Cash"], ["Food"]);

    private static GeminiIntentProvider Create(StubHttpHandler handler, string apiKey = "test-key") =>
        new(new HttpClient(handler) { BaseAddress = new Uri(GeminiIntentProvider.BaseUrl) },
            Options.Create(new AiSettings { Gemini = new() { ApiKey = apiKey, Model = "gemini-test" } }),
            NullLogger<GeminiIntentProvider>.Instance);

    private const string BalanceReply =
        """{"candidates":[{"content":{"parts":[{"text":"thinking...","thought":true},{"text":"{\"intent\":\"balance\"}"}]}}]}""";

    [Fact]
    public async Task Parse_SendsQuestionAndNames_WithKeyInHeader()
    {
        var handler = new StubHttpHandler(_ => StubHttpHandler.Json(BalanceReply));

        await Create(handler).ParseAsync(Context);

        var request = handler.LastRequest!;
        Assert.Equal("https://generativelanguage.googleapis.com/v1beta/models/gemini-test:generateContent", request.RequestUri!.ToString());
        Assert.Equal("test-key", request.Headers.GetValues("x-goog-api-key").Single());

        using var body = JsonDocument.Parse(handler.LastBody!);
        Assert.Equal("What's my balance?", body.RootElement.GetProperty("contents")[0].GetProperty("parts")[0].GetProperty("text").GetString());
        Assert.Contains("Accounts: Cash", body.RootElement.GetProperty("systemInstruction").GetProperty("parts")[0].GetProperty("text").GetString());
    }

    [Fact]
    public async Task Parse_SkipsThoughtParts()
    {
        var handler = new StubHttpHandler(_ => StubHttpHandler.Json(BalanceReply));

        var intent = await Create(handler).ParseAsync(Context);

        Assert.Equal(ChatIntentType.Balance, intent?.Intent);
    }

    [Fact]
    public async Task Parse_QuotaUsedUp_ReturnsNull()
    {
        var handler = new StubHttpHandler(_ => new HttpResponseMessage(HttpStatusCode.TooManyRequests));

        Assert.Null(await Create(handler).ParseAsync(Context));
    }

    [Fact]
    public async Task Parse_NetworkError_ReturnsNull()
    {
        var handler = new StubHttpHandler(_ => throw new HttpRequestException("offline"));

        Assert.Null(await Create(handler).ParseAsync(Context));
    }

    [Fact]
    public async Task Parse_NoApiKey_DoesNotCallGemini()
    {
        var handler = new StubHttpHandler(_ => StubHttpHandler.Json(BalanceReply));

        Assert.Null(await Create(handler, apiKey: "").ParseAsync(Context));
        Assert.Equal(0, handler.Calls);
    }
}