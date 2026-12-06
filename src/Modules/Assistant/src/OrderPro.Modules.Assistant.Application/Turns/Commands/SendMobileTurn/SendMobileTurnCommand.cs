using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Assistant.Application.Turns.Commands.SendMobileTurn;

public sealed record MobileTurnResponse(
    Guid TurnId,
    Guid ConversationId,
    string Status,
    string Reply,
    bool Replayed,
    string? ErrorCode,
    int? RetryAfterSeconds,
    string BusinessAction = "None",
    string? ProviderTrace = null);

public sealed record SendMobileTurnCommand(
    Guid UserId,
    Guid ConversationId,
    Guid CustomerId,
    Guid StoreId,
    string Bearer,
    string Message,
    string? IdempotencyKey,
    IReadOnlyList<AssistantCartLine>? Lines = null) : ICommand<MobileTurnResponse>;

public sealed record AssistantCartLine(Guid ProductId, int Quantity);
