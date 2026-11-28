using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Assistant.Application.Turns.Queries.GetAgentTurn;
using OrderPro.Modules.Assistant.Domain;
using OrderPro.Modules.Assistant.Domain.Conversations;

namespace OrderPro.Modules.Assistant.Application.Turns.Queries.GetAgentTurnByRequestId;

internal sealed class GetAgentTurnByRequestIdQueryHandler(IAssistantRepository store)
    : IQueryHandler<GetAgentTurnByRequestIdQuery, AgentTurnStatusResponse>
{
    public async Task<Result<AgentTurnStatusResponse>> Handle(
        GetAgentTurnByRequestIdQuery request,
        CancellationToken cancellationToken)
    {
        AgentTurn? turn = await store.GetTurnByRequestIdAsync(
            request.ConversationId,
            request.RequestId,
            cancellationToken);
        if (turn is null)
        {
            return Result.Failure<AgentTurnStatusResponse>(AssistantErrors.NotFound);
        }

        Conversation? conversation = await store.GetConversationAsync(turn.ConversationId, cancellationToken);
        if (conversation is null || conversation.UserId != request.UserId)
        {
            return Result.Failure<AgentTurnStatusResponse>(AssistantErrors.NotFound);
        }

        return AgentTurnMapping.Map(turn);
    }
}
