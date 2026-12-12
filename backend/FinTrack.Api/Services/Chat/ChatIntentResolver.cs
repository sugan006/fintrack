namespace FinTrack.Api.Services.Chat;

// Asks each configured provider in order (Gemini first, then Groq) until one gives a usable intent
public class ChatIntentResolver(IEnumerable<IChatIntentProvider> providers, ILogger<ChatIntentResolver> logger)
{
    private readonly List<IChatIntentProvider> _providers = providers.ToList();

    public bool IsAvailable => _providers.Count > 0;

    public async Task<ChatIntent?> ResolveAsync(ChatContext context, CancellationToken cancellationToken = default)
    {
        foreach (var provider in _providers)
        {
            var intent = await provider.ParseAsync(context, cancellationToken);
            if (intent is not null) return intent;
            logger.LogInformation("{Provider} gave no usable answer", provider.Name);
        }
        return null;
    }
}