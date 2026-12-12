using System.Net.Http.Json;
using System.Text.Json;
using FinTrack.Api.Common;
using Microsoft.Extensions.Options;

namespace FinTrack.Api.Services.Chat;

// Google Gemini (free tier). Sends only the instructions (date + names) and the question.
public class GeminiIntentProvider(HttpClient http, IOptions<AiSettings> options, ILogger<GeminiIntentProvider> logger)
    : IChatIntentProvider
{
    public const string BaseUrl = "https://generativelanguage.googleapis.com/";

    private readonly AiProviderSettings _settings = options.Value.Gemini;

    public string Name => "Gemini";

    public async Task<ChatIntent?> ParseAsync(ChatContext context, CancellationToken cancellationToken = default)
    {
        if (!_settings.IsConfigured) return null;

        var body = new
        {
            systemInstruction = new { parts = new[] { new { text = ChatPrompt.SystemInstruction(context) } } },
            contents = new[] { new { role = "user", parts = new[] { new { text = context.Question } } } },
            generationConfig = new { temperature = 0, responseMimeType = "application/json", maxOutputTokens = 1024 },
        };

        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Post,
                $"v1beta/models/{Uri.EscapeDataString(_settings.Model)}:generateContent")
            {
                Content = JsonContent.Create(body),
            };
            request.Headers.Add("x-goog-api-key", _settings.ApiKey); // header, so the key never appears in a URL

            using var response = await http.SendAsync(request, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                // 429 = free quota used up, 404 = wrong model name, 400/403 = bad key
                logger.LogWarning("Gemini returned HTTP {StatusCode}", (int)response.StatusCode);
                return null;
            }

            await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
            using var document = await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken);
            var intent = ChatIntentParser.Parse(ExtractText(document.RootElement));
            if (intent is null) logger.LogWarning("Gemini reply could not be read as an intent");
            return intent;
        }
        catch (Exception ex) when (ex is HttpRequestException or JsonException
                                       || (ex is TaskCanceledException && !cancellationToken.IsCancellationRequested))
        {
            // Only the type is logged: messages could contain the request URL or details
            logger.LogWarning("Gemini request failed: {Error}", ex.GetType().Name);
            return null;
        }
    }

    // candidates[0].content.parts[*].text, skipping "thought" parts that thinking models may add
    public static string? ExtractText(JsonElement root)
    {
        if (!root.TryGetProperty("candidates", out var candidates) || candidates.ValueKind != JsonValueKind.Array
            || candidates.GetArrayLength() == 0) return null;
        if (!candidates[0].TryGetProperty("content", out var content)
            || !content.TryGetProperty("parts", out var parts) || parts.ValueKind != JsonValueKind.Array) return null;

        var texts = parts.EnumerateArray()
            .Where(p => !(p.TryGetProperty("thought", out var thought) && thought.ValueKind == JsonValueKind.True))
            .Select(p => p.TryGetProperty("text", out var text) && text.ValueKind == JsonValueKind.String ? text.GetString() : null)
            .Where(t => !string.IsNullOrEmpty(t));
        var joined = string.Concat(texts);
        return joined.Length > 0 ? joined : null;
    }
}