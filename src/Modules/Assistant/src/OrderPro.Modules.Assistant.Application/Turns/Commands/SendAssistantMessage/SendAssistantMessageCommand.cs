using OrderPro.Modules.Assistant.Application.Abstractions.Assistant;

namespace OrderPro.Modules.Assistant.Application.Turns.Commands.SendAssistantMessage;

public sealed record SendAssistantMessageCommand(
    Guid UserId,
    Guid CustomerId,
    Guid StoreId,
    string Text,
    string Bearer,
    Guid? ConversationId,
    string? IdempotencyKey,
    IReadOnlySet<string>? Permissions = null,
    bool IsVisitorSession = false,
    Guid PricingUserId = default) : ICommand<AssistantTurnOutcome>;
