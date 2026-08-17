using GameBackend.Services;
using GameBackend.Tests.Fakes;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace GameBackend.Tests;

public class DailyRewardServiceTests
{
    private static readonly DateTime SampleUtcNow = new(2026, 7, 9, 3, 0, 0, DateTimeKind.Utc);

    private const string ValidQuestId = "daily_login";
    private const string PlayerId = "title_player_123";
    private const string PlayerType = "title_player_account";

    private static DailyRewardOptions DefaultOptions() => new()
    {
        CurrencyId = "currency.soft",
        RewardAmount = 50,
        Environment = "test",
        PlayFabTitleId = "TEST_TITLE"
    };

    private static DailyRewardService CreateService(
        out InMemoryDailyRewardStateStore stateStore,
        out InMemoryCurrencyWallet wallet,
        FixedClock? clock = null,
        DailyRewardOptions? options = null)
    {
        stateStore = new InMemoryDailyRewardStateStore();
        wallet = new InMemoryCurrencyWallet();
        return new DailyRewardService(
            clock ?? new FixedClock(SampleUtcNow),
            stateStore,
            wallet,
            options ?? DefaultOptions(),
            NullLogger<DailyRewardService>.Instance);
    }

    [Fact]
    public async Task FirstValidClaim_GrantsRewardAndRecordsState()
    {
        var service = CreateService(out var stateStore, out var wallet);
        var command = new ClaimDailyRewardCommand(ValidQuestId, "req-1", PlayerId, PlayerType);

        var response = await service.ClaimAsync(command);

        Assert.True(response.Success);
        Assert.True(response.NewlyClaimed);
        Assert.False(response.AlreadyClaimed);
        Assert.Equal(50, response.RewardAmount);
        Assert.Equal("currency.soft", response.RewardCurrencyId);
        Assert.Equal("2026-07-09", response.ClaimDateUtc);
        Assert.Equal(50, response.Balance);
        Assert.Null(response.ErrorCode);

        var storedBalance = await wallet.GetBalanceAsync(PlayerId, "currency.soft");
        Assert.Equal(50, storedBalance);
    }

    [Fact]
    public async Task MissingCallerEntityId_IsRejected()
    {
        var service = CreateService(out _, out var wallet);
        var command = new ClaimDailyRewardCommand(ValidQuestId, "req-1", string.Empty, PlayerType);

        var response = await service.ClaimAsync(command);

        Assert.False(response.Success);
        Assert.Equal("MissingCallerEntity", response.ErrorCode);
        Assert.Equal(0, await wallet.GetBalanceAsync(PlayerId, "currency.soft"));
    }

    [Fact]
    public async Task MissingCallerEntityType_IsRejected()
    {
        var service = CreateService(out _, out _);
        var command = new ClaimDailyRewardCommand(ValidQuestId, "req-1", PlayerId, string.Empty);

        var response = await service.ClaimAsync(command);

        Assert.False(response.Success);
        Assert.Equal("MissingCallerEntity", response.ErrorCode);
    }

    [Fact]
    public async Task SecondSameDayClaim_DoesNotGrantAgain()
    {
        var clock = new FixedClock(SampleUtcNow);
        var service = CreateService(out _, out var wallet, clock);
        var command = new ClaimDailyRewardCommand(ValidQuestId, "req-1", PlayerId, PlayerType);

        var first = await service.ClaimAsync(command);
        var second = await service.ClaimAsync(command with { ClientRequestId = "req-2" });

        Assert.True(first.NewlyClaimed);
        Assert.True(second.Success);
        Assert.False(second.NewlyClaimed);
        Assert.True(second.AlreadyClaimed);
        Assert.Equal(0, second.RewardAmount);
        Assert.Equal(50, second.Balance);

        // Only one grant should have ever reached the wallet.
        Assert.Equal(50, await wallet.GetBalanceAsync(PlayerId, "currency.soft"));
    }

    [Fact]
    public async Task RetryWithSameClientRequestId_DoesNotDoubleGrant()
    {
        var clock = new FixedClock(SampleUtcNow);
        var service = CreateService(out _, out var wallet, clock);
        var command = new ClaimDailyRewardCommand(ValidQuestId, "same-request-id", PlayerId, PlayerType);

        var first = await service.ClaimAsync(command);
        var retry = await service.ClaimAsync(command); // exact same request replayed

        Assert.True(first.NewlyClaimed);
        Assert.True(retry.AlreadyClaimed);
        Assert.Equal(50, await wallet.GetBalanceAsync(PlayerId, "currency.soft"));
    }

    [Fact]
    public async Task ConcurrentDuplicateClaims_OnlyGrantOnce()
    {
        var clock = new FixedClock(SampleUtcNow);
        var service = CreateService(out _, out var wallet, clock);
        var command = new ClaimDailyRewardCommand(ValidQuestId, "req-1", PlayerId, PlayerType);

        var tasks = Enumerable.Range(0, 10).Select(_ => service.ClaimAsync(command));
        var responses = await Task.WhenAll(tasks);

        Assert.Single(responses, r => r.NewlyClaimed);
        Assert.Equal(50, await wallet.GetBalanceAsync(PlayerId, "currency.soft"));
    }

    [Fact]
    public async Task UnknownQuestId_RejectedWithoutMutation()
    {
        var service = CreateService(out var stateStore, out var wallet);
        var command = new ClaimDailyRewardCommand("some_other_quest", "req-1", PlayerId, PlayerType);

        var response = await service.ClaimAsync(command);

        Assert.False(response.Success);
        Assert.Equal("UnknownQuest", response.ErrorCode);
        Assert.Equal(0, await wallet.GetBalanceAsync(PlayerId, "currency.soft"));
    }

    [Fact]
    public async Task StateStoreFailure_ReturnsUpstreamPlayFabError_WithoutGrant()
    {
        var wallet = new InMemoryCurrencyWallet();
        var service = new DailyRewardService(
            new FixedClock(SampleUtcNow),
            new ThrowingDailyRewardStateStore(),
            wallet,
            DefaultOptions(),
            NullLogger<DailyRewardService>.Instance);
        var command = new ClaimDailyRewardCommand(ValidQuestId, "req-1", PlayerId, PlayerType);

        var response = await service.ClaimAsync(command);

        Assert.False(response.Success);
        Assert.Equal("UpstreamPlayFabError", response.ErrorCode);
        Assert.Equal(0, await wallet.GetBalanceAsync(PlayerId, "currency.soft"));
    }

    [Fact]
    public async Task CurrencyWalletFailure_ReturnsUpstreamPlayFabError_AndReleasesReservationForRetry()
    {
        var stateStore = new InMemoryDailyRewardStateStore();
        var failingWallet = new ThrowingCurrencyWallet();
        var service = new DailyRewardService(
            new FixedClock(SampleUtcNow),
            stateStore,
            failingWallet,
            DefaultOptions(),
            NullLogger<DailyRewardService>.Instance);
        var command = new ClaimDailyRewardCommand(ValidQuestId, "req-1", PlayerId, PlayerType);

        var response = await service.ClaimAsync(command);

        Assert.False(response.Success);
        Assert.Equal("UpstreamPlayFabError", response.ErrorCode);
        Assert.True(failingWallet.GrantCalled);

        // Reservation should have been released, allowing a later retry against a healthy wallet.
        var idempotencyKey = "daily_login:title_player_123:2026-07-09";
        var canRetry = await stateStore.TryBeginClaimAsync(idempotencyKey);
        Assert.True(canRetry);
    }
}
