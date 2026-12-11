using FinTrack.Api.Entities;

namespace FinTrack.Api.Services;

// Tells the admin about events that need attention. Implementations must never throw.
public interface INotifier
{
    Task NotifyAccessRequestAsync(User user, CancellationToken cancellationToken = default);
}