namespace FinTrack.Api.Services.Chat;

// One AI service (Gemini, Groq, or a fake in tests) that turns a question into a ChatIntent
public interface IChatIntentProvider
{
    string Name { get; }

    // Returns null when the provider can't answer right now (quota, timeout, bad reply),
    // so the next provider can try
    Task<ChatIntent?> ParseAsync(ChatContext context, CancellationToken cancellationToken = default);
}