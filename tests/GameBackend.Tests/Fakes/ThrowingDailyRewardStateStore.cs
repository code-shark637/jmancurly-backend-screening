using GameBackend.Services;

namespace GameBackend.Tests.Fakes;

/// <summary>Simulates a failing state store dependency (e.g. Table Storage/Cosmos outage).</summary>
public class ThrowingDailyRewardStateStore : IDailyRewardStateStore
{
    public Task<bool> TryBeginClaimAsync(string idempotencyKey, CancellationToken cancellationToken = default)
        => throw new InvalidOperationException("Simulated state store failure.");

    public Task ReleaseClaimAsync(string idempotencyKey, CancellationToken cancellationToken = default)
        => throw new InvalidOperationException("Simulated state store failure.");
}
