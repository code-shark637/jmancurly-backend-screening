using System.Text.Json.Serialization;

namespace GameBackend.Models;

public record ClaimDailyRewardResponse
{
    [JsonPropertyName("success")]
    public bool Success { get; init; }

    [JsonPropertyName("questId")]
    public string? QuestId { get; init; }

    [JsonPropertyName("playerEntityId")]
    public string? PlayerEntityId { get; init; }

    [JsonPropertyName("claimDateUtc")]
    public string? ClaimDateUtc { get; init; }

    [JsonPropertyName("rewardCurrencyId")]
    public string? RewardCurrencyId { get; init; }

    [JsonPropertyName("rewardAmount")]
    public int RewardAmount { get; init; }

    [JsonPropertyName("newlyClaimed")]
    public bool NewlyClaimed { get; init; }

    [JsonPropertyName("alreadyClaimed")]
    public bool AlreadyClaimed { get; init; }

    [JsonPropertyName("balance")]
    public int? Balance { get; init; }

    [JsonPropertyName("errorCode")]
    public string? ErrorCode { get; init; }

    [JsonPropertyName("errorMessage")]
    public string? ErrorMessage { get; init; }

    public static ClaimDailyRewardResponse NewlyClaimedResult(
        string questId, string playerEntityId, string claimDateUtc, string rewardCurrencyId, int rewardAmount, int balance) => new()
    {
        Success = true,
        QuestId = questId,
        PlayerEntityId = playerEntityId,
        ClaimDateUtc = claimDateUtc,
        RewardCurrencyId = rewardCurrencyId,
        RewardAmount = rewardAmount,
        NewlyClaimed = true,
        AlreadyClaimed = false,
        Balance = balance,
        ErrorCode = null,
        ErrorMessage = null
    };

    public static ClaimDailyRewardResponse AlreadyClaimedResult(
        string questId, string playerEntityId, string claimDateUtc, string rewardCurrencyId, int balance) => new()
    {
        Success = true,
        QuestId = questId,
        PlayerEntityId = playerEntityId,
        ClaimDateUtc = claimDateUtc,
        RewardCurrencyId = rewardCurrencyId,
        RewardAmount = 0,
        NewlyClaimed = false,
        AlreadyClaimed = true,
        Balance = balance,
        ErrorCode = null,
        ErrorMessage = null
    };

    public static ClaimDailyRewardResponse Error(
        string? questId, string? playerEntityId, string errorCode, string errorMessage) => new()
    {
        Success = false,
        QuestId = questId,
        PlayerEntityId = playerEntityId,
        ClaimDateUtc = null,
        RewardCurrencyId = null,
        RewardAmount = 0,
        NewlyClaimed = false,
        AlreadyClaimed = false,
        Balance = null,
        ErrorCode = errorCode,
        ErrorMessage = errorMessage
    };
}
