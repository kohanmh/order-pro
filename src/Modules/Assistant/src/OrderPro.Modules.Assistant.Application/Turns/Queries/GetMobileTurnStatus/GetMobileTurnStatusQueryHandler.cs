using OrderPro.Modules.Assistant.Application.Conversations.Queries;
using OrderPro.Modules.Assistant.Application.Turns.Queries;
using OrderPro.Modules.Assistant.Application.Messages.Queries;
using OrderPro.Modules.Assistant.Application.Memories.Queries;
using OrderPro.Modules.Assistant.Domain.Conversations;

namespace OrderPro.Modules.Assistant.Application.Turns.Queries.GetMobileTurnStatus;

internal sealed class GetMobileTurnStatusQueryHandler(IAgentTurnQueryRepository agentTurnRepository, IConversationQueryRepository conversationRepository)
    : IQueryHandler<GetMobileTurnStatusQuery, MobileTurnStatusResponse>
{
    public async Task<Result<MobileTurnStatusResponse>> Handle(
        GetMobileTurnStatusQuery request,
        CancellationToken cancellationToken)
    {
        AgentTurn? turn = await agentTurnRepository.GetTurnAsync(request.TurnId, cancellationToken);
        if (turn is null)
        {
            return Result.Failure<MobileTurnStatusResponse>(AssistantErrors.NotFound);
        }

        Conversation? conversation = await conversationRepository.GetConversationAsync(turn.ConversationId, cancellationToken);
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
