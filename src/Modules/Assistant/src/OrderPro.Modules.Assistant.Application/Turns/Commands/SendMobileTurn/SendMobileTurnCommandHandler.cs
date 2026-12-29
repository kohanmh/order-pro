using OrderPro.Modules.Assistant.Application.Abstractions.Assistant;

namespace OrderPro.Modules.Assistant.Application.Turns.Commands.SendMobileTurn;

internal sealed class SendMobileTurnCommandHandler(IAssistantTurnRunner runner)
    : ICommandHandler<SendMobileTurnCommand, MobileTurnResponse>
{
    public async Task<Result<MobileTurnResponse>> Handle(
        SendMobileTurnCommand request,
        CancellationToken cancellationToken)
    {
        Result<AssistantTurnOutcome> result = await runner.RunAsync(
            new AssistantTurnRequest(
                request.UserId,
                request.ConversationId,
                request.CustomerId,
                request.StoreId,
                request.Bearer,
                request.Message,
                request.IdempotencyKey,
                CreateConversationIfMissing: false,
                request.Lines?.Select(line => (line.ProductId, line.Quantity, line.Unit)).ToArray(),
                request.Permissions,
                request.IsVisitorSession,
                request.PricingUserId),
            cancellationToken);
        if (result.IsFailure)
        {
            return Result.Failure<MobileTurnResponse>(result.Error);
        }

        AssistantTurnOutcome outcome = result.Value;
        return new MobileTurnResponse(
            outcome.TurnId,
            outcome.ConversationId,
            outcome.Status,
            outcome.Reply,
            outcome.Replayed,
            outcome.ErrorCode,
            outcome.RetryAfterSeconds,
            outcome.BusinessAction,
            outcome.ProviderTrace,
            outcome.Products);
    }
}
