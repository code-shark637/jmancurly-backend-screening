namespace GameBackend.Services;

/// <summary>
/// Server-owned configuration for the daily reward. Values are sourced from app settings /
/// environment variables (see infra/main.bicep), never from client input.
/// </summary>
public class DailyRewardOptions
{
    public const string SupportedQuestId = "daily_login";

    public string CurrencyId { get; init; } = "currency.soft";
    public int RewardAmount { get; init; } = 50;
    public string Environment { get; init; } = "local";
    public string PlayFabTitleId { get; init; } = string.Empty;

    public static DailyRewardOptions FromEnvironment()
    {
        return new DailyRewardOptions
        {
            CurrencyId = System.Environment.GetEnvironmentVariable("DAILY_REWARD_CURRENCY_ID") ?? "currency.soft",
            RewardAmount = int.TryParse(System.Environment.GetEnvironmentVariable("DAILY_REWARD_AMOUNT"), out var amount)
                ? amount
                : 50,
            Environment = System.Environment.GetEnvironmentVariable("ENVIRONMENT") ?? "local",
            PlayFabTitleId = System.Environment.GetEnvironmentVariable("PLAYFAB_TITLE_ID") ?? string.Empty
        };
    }
}
