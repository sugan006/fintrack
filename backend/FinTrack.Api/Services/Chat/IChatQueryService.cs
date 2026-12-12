namespace FinTrack.Api.Services.Chat;

public interface IChatQueryService
{
    // The names the AI may see for this user (no amounts)
    Task<ChatContext> BuildContextAsync(int userId, string question, DateOnly today, CancellationToken cancellationToken = default);

    // Calculates the answer from this user's data
    Task<ChatAnswer> AnswerAsync(int userId, ChatIntent intent, DateOnly today, CancellationToken cancellationToken = default);
}