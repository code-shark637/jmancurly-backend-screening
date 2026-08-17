using System.Collections.Concurrent;

namespace GameBackend.Services;

/// <summary>
/// Abstraction over the player's virtual currency balance. In production this would call
/// PlayFab's Economy/Inventory APIs. This in-memory implementation is a fake for this stage.
/// </summary>
public interface ICurrencyWallet
{
    /// <summary>Grants <paramref name="amount"/> of <paramref name="currencyId"/> and returns the new balance.</summary>
    Task<int> GrantAsync(string playerEntityId, string currencyId, int amount, CancellationToken cancellationToken = default);

    Task<int> GetBalanceAsync(string playerEntityId, string currencyId, CancellationToken cancellationToken = default);
}

public class InMemoryCurrencyWallet : ICurrencyWallet
{
    private readonly ConcurrentDictionary<string, int> _balances = new();

    public Task<int> GrantAsync(string playerEntityId, string currencyId, int amount, CancellationToken cancellationToken = default)
    {
        var key = Key(playerEntityId, currencyId);
        var newBalance = _balances.AddOrUpdate(key, amount, (_, existing) => existing + amount);
        return Task.FromResult(newBalance);
    }

    public Task<int> GetBalanceAsync(string playerEntityId, string currencyId, CancellationToken cancellationToken = default)
    {
        var key = Key(playerEntityId, currencyId);
        return Task.FromResult(_balances.TryGetValue(key, out var balance) ? balance : 0);
    }

    private static string Key(string playerEntityId, string currencyId) => $"{playerEntityId}:{currencyId}";
}
