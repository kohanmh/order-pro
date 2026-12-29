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
    IReadOnlyList<(Guid ProductId, int Quantity, string? Unit)>? CartLines = null,
    IReadOnlySet<string>? Permissions = null,
    bool IsVisitorSession = false,
    Guid PricingUserId = default,
    Guid? VisitorVendorBranchId = null);

public sealed record AssistantProductPresentation(
    Guid ProductId,
    string Name,
    string? Brand,
    decimal? Price,
    string? Currency,
    decimal? DiscountPercent,
    bool DiscountConfirmed,
    decimal? FinalAmount,
    int? Quantity,
    string? Unit,
    string? OrderabilityStatus,
    string? SkipReason,
    string? SuggestionReason);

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
    string? ProviderTrace = null,
    IReadOnlyList<AssistantProductPresentation>? Products = null);

public interface IAssistantTurnRunner
{
    Task<Result<AssistantTurnOutcome>> RunAsync(AssistantTurnRequest request, CancellationToken cancellationToken);
}
