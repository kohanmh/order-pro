using OrderPro.Modules.Assistant.Application.Abstractions.Assistant;

namespace OrderPro.Modules.Assistant.Application.Turns.Commands.SendAssistantMessage;

internal sealed class SendAssistantMessageCommandHandler(IAssistantTurnRunner runner)
    : ICommandHandler<SendAssistantMessageCommand, AssistantTurnOutcome>
{
    public Task<Result<AssistantTurnOutcome>> Handle(
        SendAssistantMessageCommand request,
        CancellationToken cancellationToken) =>
        runner.RunAsync(
            new AssistantTurnRequest(
                request.UserId,
                request.ConversationId ?? Guid.Empty,
                request.CustomerId,
                request.StoreId,
                request.Bearer,
                request.Text,
                request.IdempotencyKey,
                CreateConversationIfMissing: true,
                Permissions: request.Permissions,
                IsVisitorSession: request.IsVisitorSession,
                PricingUserId: request.PricingUserId),
            cancellationToken);
}
