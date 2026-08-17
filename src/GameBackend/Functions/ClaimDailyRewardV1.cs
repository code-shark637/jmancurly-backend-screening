using System.Net;
using System.Text.Json;
using GameBackend.Models;
using GameBackend.Services;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Azure.Functions.Worker.Http;
using Microsoft.Extensions.Logging;

namespace GameBackend.Functions;

/// <summary>
/// HTTP POST entry point that mimics a PlayFab ExecuteFunction -> Azure Function call.
/// Responsible only for HTTP/transport concerns (parsing, status codes); all business
/// logic lives in <see cref="IDailyRewardService"/> so it stays testable without an HTTP host.
/// </summary>
public class ClaimDailyRewardV1
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private readonly IDailyRewardService _dailyRewardService;
    private readonly ILogger<ClaimDailyRewardV1> _logger;

    public ClaimDailyRewardV1(IDailyRewardService dailyRewardService, ILogger<ClaimDailyRewardV1> logger)
    {
        _dailyRewardService = dailyRewardService;
        _logger = logger;
    }

    [Function("ClaimDailyRewardV1")]
    public async Task<HttpResponseData> Run(
        [HttpTrigger(AuthorizationLevel.Function, "post", Route = "ClaimDailyRewardV1")] HttpRequestData req,
        FunctionContext context)
    {
        string body;
        try
        {
            body = await req.ReadAsStringAsync() ?? string.Empty;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to read request body.");
            return await WriteResponseAsync(req, HttpStatusCode.BadRequest,
                ClaimDailyRewardResponse.Error(null, null, "BadRequest", "Unable to read request body."));
        }

        if (string.IsNullOrWhiteSpace(body))
        {
            return await WriteResponseAsync(req, HttpStatusCode.BadRequest,
                ClaimDailyRewardResponse.Error(null, null, "BadRequest", "Request body is empty."));
        }

        PlayFabFunctionRequest? playFabRequest;
        try
        {
            playFabRequest = JsonSerializer.Deserialize<PlayFabFunctionRequest>(body, JsonOptions);
        }
        catch (JsonException ex)
        {
            _logger.LogWarning(ex, "Malformed JSON payload.");
            return await WriteResponseAsync(req, HttpStatusCode.BadRequest,
                ClaimDailyRewardResponse.Error(null, null, "BadRequest", "Request body is not valid JSON."));
        }

        var questId = playFabRequest?.FunctionArgument?.QuestId;
        if (playFabRequest is null || string.IsNullOrWhiteSpace(questId))
        {
            return await WriteResponseAsync(req, HttpStatusCode.BadRequest,
                ClaimDailyRewardResponse.Error(questId, null, "BadRequest", "FunctionArgument.questId is required."));
        }

        // Player identity is taken only from the trusted PlayFab-forwarded CallerEntityProfile.
        // FunctionArgument.clientPlayerId (client-owned) is intentionally never read here.
        var command = new ClaimDailyRewardCommand(
            QuestId: questId,
            ClientRequestId: playFabRequest.FunctionArgument?.ClientRequestId,
            PlayerEntityId: playFabRequest.CallerEntityProfile?.Entity?.Id ?? string.Empty,
            PlayerEntityType: playFabRequest.CallerEntityProfile?.Entity?.Type ?? string.Empty);

        var response = await _dailyRewardService.ClaimAsync(command, context.CancellationToken);
        return await WriteResponseAsync(req, MapStatusCode(response.ErrorCode), response);
    }

    private static HttpStatusCode MapStatusCode(string? errorCode) => errorCode switch
    {
        null => HttpStatusCode.OK,
        "BadRequest" => HttpStatusCode.BadRequest,
        "MissingCallerEntity" => HttpStatusCode.BadRequest,
        "UnknownQuest" => HttpStatusCode.BadRequest,
        "UpstreamPlayFabError" => HttpStatusCode.BadGateway,
        _ => HttpStatusCode.InternalServerError
    };

    private static async Task<HttpResponseData> WriteResponseAsync(
        HttpRequestData req, HttpStatusCode statusCode, ClaimDailyRewardResponse payload)
    {
        var response = req.CreateResponse(statusCode);
        response.Headers.Add("Content-Type", "application/json; charset=utf-8");
        await response.WriteStringAsync(JsonSerializer.Serialize(payload, JsonOptions));
        return response;
    }
}
