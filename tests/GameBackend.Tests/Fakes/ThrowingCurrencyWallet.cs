using GameBackend.Services;

namespace GameBackend.Tests.Fakes;

/// <summary>Simulates a failing PlayFab inventory/currency dependency.</summary>
public class ThrowingCurrencyWallet : ICurrencyWallet
{
    public bool GrantCalled { get; private set; }

    public Task<int> GrantAsync(string playerEntityId, string currencyId, int amount, CancellationToken cancellationToken = default)
    {
        GrantCalled = true;
        throw new InvalidOperationException("Simulated currency wallet failure.");
    }

    public Task<int> GetBalanceAsync(string playerEntityId, string currencyId, CancellationToken cancellationToken = default)
        => throw new InvalidOperationException("Simulated currency wallet failure.");
}
