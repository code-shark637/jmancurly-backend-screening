namespace GameBackend.Services;

/// <summary>
/// Trusted, already-extracted inputs for a claim attempt. Built by the Function from the
/// PlayFab payload; never contains client-owned identity fields like clientPlayerId.
/// </summary>
public record ClaimDailyRewardCommand(
    string QuestId,
    string? ClientRequestId,
    string PlayerEntityId,
    string PlayerEntityType);
