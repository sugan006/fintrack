using FinTrack.Api.Entities;

namespace FinTrack.Api.Services;

// Used when Telegram is not configured (local development without a bot, CI).
public class NoOpNotifier : INotifier
{
    public Task NotifyAccessRequestAsync(User user, CancellationToken cancellationToken = default) =>
        Task.CompletedTask;
}