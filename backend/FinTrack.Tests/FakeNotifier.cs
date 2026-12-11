using FinTrack.Api.Entities;
using FinTrack.Api.Services;

namespace FinTrack.Tests;

// Records alerts instead of sending them, so tests can check what was sent.
public class FakeNotifier : INotifier
{
    public List<User> AccessRequests { get; } = [];

    public Task NotifyAccessRequestAsync(User user, CancellationToken cancellationToken = default)
    {
        AccessRequests.Add(user);
        return Task.CompletedTask;
    }
}