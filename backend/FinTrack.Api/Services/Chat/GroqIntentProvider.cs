using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using FinTrack.Api.Common;
using Microsoft.Extensions.Options;

namespace FinTrack.Api.Services.Chat;

// Optional fallback: Groq (OpenAI-compatible API). Only used when Ai:Groq:ApiKey and Model are set.
public class GroqIntentProvider(HttpClient http, IOptions<AiSettings> options, ILogger<GroqIntentProvider> logger)
    : IChatIntentProvider
{
    public const string BaseUrl = "https://api.groq.com/";

    private readonly AiProviderSettings _settings = options.Value.Groq;

    public string Name => "Groq";

    public async Task<ChatIntent?> ParseAsync(ChatContext context, CancellationToken cancellationToken = default)
    {
        if (!_settings.IsConfigured) return null;

        var body = new
        {
            model = _settings.Model,
            messages = new[]
            {
                new { role = "system", content = ChatPrompt.SystemInstruction(context) },
                new { role = "user", content = context.Question },
            },
            temperature = 0,
            max_tokens = 300,
            response_format = new { type = "json_object" },
        };

        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, "openai/v1/chat/completions")
            {
                Content = JsonContent.Create(body),
            };
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _settings.ApiKey);

            using var response = await http.SendAsync(request, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                logger.LogWarning("Groq returned HTTP {StatusCode}", (int)response.StatusCode);
                return null;
            }

            await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
            using var document = await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken);
            return ChatIntentParser.Parse(ExtractText(document.RootElement));
        }
        catch (Exception ex) when (ex is HttpRequestException or JsonException
                                       || (ex is TaskCanceledException && !cancellationToken.IsCancellationRequested))
        {
            logger.LogWarning("Groq request failed: {Error}", ex.GetType().Name);
            return null;
        }
    }

    // choices[0].message.content
    public static string? ExtractText(JsonElement root) =>
        root.TryGetProperty("choices", out var choices) && choices.ValueKind == JsonValueKind.Array
        && choices.GetArrayLength() > 0
        && choices[0].TryGetProperty("message", out var message)
        && message.TryGetProperty("content", out var content) && content.ValueKind == JsonValueKind.String
            ? content.GetString()
            : null;
}