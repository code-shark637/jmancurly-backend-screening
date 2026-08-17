using System.Collections.Concurrent;

namespace GameBackend.Services;

/// <summary>
/// Tracks which idempotency keys (quest:player:date) have already been claimed.
/// In production this would be backed by PlayFab player data / Table Storage / Cosmos DB
/// with a conditional/atomic write. This in-memory implementation is a fake for this stage.
/// </summary>
public interface IDailyRewardStateStore
{
    /// <summary>
    /// Atomically reserves the claim for <paramref name="idempotencyKey"/>.
    /// Returns true if this call is the first to reserve the key (newly claimed),
    /// or false if the key was already reserved (duplicate/already-claimed).
    /// </summary>
    Task<bool> TryBeginClaimAsync(string idempotencyKey, CancellationToken cancellationToken = default);

    /// <summary>
    /// Rolls back a reservation made by <see cref="TryBeginClaimAsync"/>, used when a
    /// downstream step (e.g. currency grant) fails after the reservation succeeded so
    /// the player is not permanently locked out of a legitimate retry.
    /// </summary>
    Task ReleaseClaimAsync(string idempotencyKey, CancellationToken cancellationToken = default);
}

public class InMemoryDailyRewardStateStore : IDailyRewardStateStore
{
    private readonly ConcurrentDictionary<string, byte> _claims = new();

    public Task<bool> TryBeginClaimAsync(string idempotencyKey, CancellationToken cancellationToken = default)
    {
        var isNew = _claims.TryAdd(idempotencyKey, 0);
        return Task.FromResult(isNew);
    }

    public Task ReleaseClaimAsync(string idempotencyKey, CancellationToken cancellationToken = default)
    {
        _claims.TryRemove(idempotencyKey, out _);
        return Task.CompletedTask;
    }
}
