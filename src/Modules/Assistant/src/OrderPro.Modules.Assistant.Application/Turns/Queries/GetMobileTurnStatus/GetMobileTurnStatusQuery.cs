using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Assistant.Application.Turns.Queries.GetMobileTurnStatus;

public sealed record MobileTurnStatusResponse(
    Guid TurnId,
    string Status,
    string? Reply,
    string? ErrorCode,
    string? ErrorMessage,
    int? RetryAfterSeconds,
    string BusinessAction = "None");

public sealed record GetMobileTurnStatusQuery(Guid UserId, Guid TurnId) : IQuery<MobileTurnStatusResponse>;
