using FinTrack.Api.Services.Chat;

namespace FinTrack.Tests;

// Stands in for Gemini/Groq in tests: returns a fixed answer and records what it was asked
public class FakeChatIntentProvider(ChatIntent? result, string name = "Fake") : IChatIntentProvider
{
    public int Calls { get; private set; }
    public ChatContext? LastContext { get; private set; }

    public string Name => name;

    public Task<ChatIntent?> ParseAsync(ChatContext context, CancellationToken cancellationToken = default)
    {
        Calls++;
        LastContext = context;
        return Task.FromResult(result);
    }
}