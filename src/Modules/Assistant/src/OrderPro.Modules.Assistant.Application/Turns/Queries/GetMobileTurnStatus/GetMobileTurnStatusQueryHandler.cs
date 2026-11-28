using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Assistant.Domain;
using OrderPro.Modules.Assistant.Domain.Conversations;

namespace OrderPro.Modules.Assistant.Application.Turns.Queries.GetMobileTurnStatus;

internal sealed class GetMobileTurnStatusQueryHandler(IAssistantRepository store)
    : IQueryHandler<GetMobileTurnStatusQuery, MobileTurnStatusResponse>
{
    public async Task<Result<MobileTurnStatusResponse>> Handle(
        GetMobileTurnStatusQuery request,
        CancellationToken cancellationToken)
    {
        AgentTurn? turn = await store.GetTurnAsync(request.TurnId, cancellationToken);
        if (turn is null)
        {
            return Result.Failure<MobileTurnStatusResponse>(AssistantErrors.NotFound);
        }

        Conversation? conversation = await store.GetConversationAsync(turn.ConversationId, cancellationToken);
        if (conversation is null || conversation.UserId != request.UserId)
        {
            return Result.Failure<MobileTurnStatusResponse>(AssistantErrors.NotFound);
        }

        return new MobileTurnStatusResponse(
            turn.Id,
            turn.Status.ToString(),
            turn.AssistantText,
            turn.ErrorCode,
            turn.ErrorMessage,
            turn.RetryAfterSeconds,
            turn.BusinessAction);
    }
}
