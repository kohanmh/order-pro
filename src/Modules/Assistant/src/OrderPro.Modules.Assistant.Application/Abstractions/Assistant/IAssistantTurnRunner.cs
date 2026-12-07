using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Assistant.Application.Abstractions.Assistant;

public sealed record AssistantTurnRequest(
    Guid UserId,
    Guid ConversationId,
    Guid CustomerId,
    Guid StoreId,
    string Bearer,
    string Message,
    string? IdempotencyKey,
    bool CreateConversationIfMissing,
    IReadOnlyList<(Guid ProductId, int Quantity)>? CartLines = null);

public sealed record AssistantTurnOutcome(
    Guid TurnId,
    Guid ConversationId,
    string Status,
    string Reply,
    bool Replayed,
    string? ErrorCode,
    string? ErrorMessage,
    int? RetryAfterSeconds,
    string BusinessAction = "None",
    string? ProviderTrace = null);

public interface IAssistantTurnRunner
{
    Task<Result<AssistantTurnOutcome>> RunAsync(AssistantTurnRequest request, CancellationToken cancellationToken);
}
