using GameBackend.Models;

namespace GameBackend.Services;

public interface IDailyRewardService
{
    Task<ClaimDailyRewardResponse> ClaimAsync(ClaimDailyRewardCommand command, CancellationToken cancellationToken = default);
}
