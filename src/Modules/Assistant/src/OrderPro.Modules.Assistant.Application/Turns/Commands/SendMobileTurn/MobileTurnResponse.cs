using OrderPro.Modules.Assistant.Application.Abstractions.Assistant;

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
    string? ProviderTrace = null,
    IReadOnlyList<AssistantProductPresentation>? Products = null);
