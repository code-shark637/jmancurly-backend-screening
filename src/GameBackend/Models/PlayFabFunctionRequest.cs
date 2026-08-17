using System.Text.Json.Serialization;

namespace GameBackend.Models;

/// <summary>
/// Mocked shape of the payload PlayFab's ExecuteFunction forwards to an Azure Function.
/// Only the fields needed for this exercise are modeled.
/// </summary>
public record PlayFabFunctionRequest
{
    [JsonPropertyName("FunctionArgument")]
    public FunctionArgument? FunctionArgument { get; init; }

    [JsonPropertyName("CallerEntityProfile")]
    public CallerEntityProfile? CallerEntityProfile { get; init; }

    [JsonPropertyName("TitleAuthenticationContext")]
    public TitleAuthenticationContext? TitleAuthenticationContext { get; init; }
}

public record FunctionArgument
{
    [JsonPropertyName("questId")]
    public string? QuestId { get; init; }

    [JsonPropertyName("clientRequestId")]
    public string? ClientRequestId { get; init; }

    /// <summary>
    /// Client-supplied and therefore UNTRUSTED. Never used to identify the player.
    /// Kept only so the DTO matches the documented request contract.
    /// </summary>
    [JsonPropertyName("clientPlayerId")]
    public string? ClientPlayerId { get; init; }
}

public record CallerEntityProfile
{
    [JsonPropertyName("Entity")]
    public EntityKey? Entity { get; init; }
}

public record EntityKey
{
    [JsonPropertyName("Id")]
    public string? Id { get; init; }

    [JsonPropertyName("Type")]
    public string? Type { get; init; }
}

public record TitleAuthenticationContext
{
    [JsonPropertyName("Id")]
    public string? Id { get; init; }

    [JsonPropertyName("EntityToken")]
    public string? EntityToken { get; init; }
}
