using GameBackend.Models;
using Microsoft.Extensions.Logging;

namespace GameBackend.Services;

/// <summary>
/// Core business logic for the daily login reward claim. Deliberately free of any HTTP
/// concerns so it can be unit tested directly without spinning up a Functions host.
/// </summary>
public class DailyRewardService : IDailyRewardService
{
    private readonly IClock _clock;
    private readonly IDailyRewardStateStore _stateStore;
    private readonly ICurrencyWallet _wallet;
    private readonly DailyRewardOptions _options;
    private readonly ILogger<DailyRewardService> _logger;

    public DailyRewardService(
        IClock clock,
        IDailyRewardStateStore stateStore,
        ICurrencyWallet wallet,
        DailyRewardOptions options,
        ILogger<DailyRewardService> logger)
    {
        _clock = clock;
        _stateStore = stateStore;
        _wallet = wallet;
        _options = options;
        _logger = logger;
    }

    public async Task<ClaimDailyRewardResponse> ClaimAsync(ClaimDailyRewardCommand command, CancellationToken cancellationToken = default)
    {
        if (!string.Equals(command.QuestId, DailyRewardOptions.SupportedQuestId, StringComparison.Ordinal))
        {
            return ClaimDailyRewardResponse.Error(
                command.QuestId, null, "UnknownQuest", $"Quest '{command.QuestId}' is not supported.");
        }

        if (string.IsNullOrWhiteSpace(command.PlayerEntityId) || string.IsNullOrWhiteSpace(command.PlayerEntityType))
        {
            return ClaimDailyRewardResponse.Error(
                command.QuestId, null, "MissingCallerEntity",
                "CallerEntityProfile.Entity.Id and CallerEntityProfile.Entity.Type are required.");
        }

        var claimDate = DateOnly.FromDateTime(_clock.UtcNow.Date);
        var claimDateUtc = claimDate.ToString("yyyy-MM-dd");
        var idempotencyKey = $"{command.QuestId}:{command.PlayerEntityId}:{claimDateUtc}";

        try
        {
            var isFirstClaim = await _stateStore.TryBeginClaimAsync(idempotencyKey, cancellationToken);

            if (!isFirstClaim)
            {
                var existingBalance = await _wallet.GetBalanceAsync(command.PlayerEntityId, _options.CurrencyId, cancellationToken);
                return ClaimDailyRewardResponse.AlreadyClaimedResult(
                    command.QuestId, command.PlayerEntityId, claimDateUtc, _options.CurrencyId, existingBalance);
            }

            try
            {
                var newBalance = await _wallet.GrantAsync(command.PlayerEntityId, _options.CurrencyId, _options.RewardAmount, cancellationToken);
                return ClaimDailyRewardResponse.NewlyClaimedResult(
                    command.QuestId, command.PlayerEntityId, claimDateUtc, _options.CurrencyId, _options.RewardAmount, newBalance);
            }
            catch
            {
                // Roll back the reservation so a legitimate retry is not permanently blocked
                // by a transient inventory failure.
                await _stateStore.ReleaseClaimAsync(idempotencyKey, cancellationToken);
                throw;
            }
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogError(ex, "Upstream dependency failed while claiming quest {QuestId} for player {PlayerEntityId} on {ClaimDateUtc}.",
                command.QuestId, command.PlayerEntityId, claimDateUtc);
            return ClaimDailyRewardResponse.Error(
                command.QuestId, command.PlayerEntityId, "UpstreamPlayFabError",
                "An upstream dependency failed while processing the claim.");
        }
    }
}
