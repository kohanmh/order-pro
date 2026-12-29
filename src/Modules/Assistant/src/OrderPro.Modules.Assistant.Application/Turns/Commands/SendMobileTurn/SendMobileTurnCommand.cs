namespace OrderPro.Modules.Assistant.Application.Turns.Commands.SendMobileTurn;

public sealed record SendMobileTurnCommand(
    Guid UserId,
    Guid ConversationId,
    Guid CustomerId,
    Guid StoreId,
    string Bearer,
    string Message,
    string? IdempotencyKey,
    IReadOnlyList<AssistantCartLine>? Lines = null,
    IReadOnlySet<string>? Permissions = null,
    bool IsVisitorSession = false,
    Guid PricingUserId = default) : ICommand<MobileTurnResponse>;

public sealed record AssistantCartLine(Guid ProductId, int Quantity, string? Unit = null);
