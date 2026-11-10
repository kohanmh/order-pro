namespace OrderPro.Modules.Assistant.Application.Turns.Queries.GetAgentTurn;

public sealed record AgentTurnStatusResponse(
    Guid Id,
    Guid ConversationId,
    string Status,
    string RequestId,
    string? Reply,
    string? ErrorCode,
    string? ErrorMessage,
    int? RetryAfterSeconds,
    DateTime CreatedAtUtc,
    DateTime UpdatedAtUtc,
    string BusinessAction = "None",
    string? ProviderTrace = null);
