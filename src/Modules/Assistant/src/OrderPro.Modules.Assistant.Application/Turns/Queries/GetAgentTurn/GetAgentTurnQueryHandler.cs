using OrderPro.Modules.Assistant.Application.Conversations.Queries;
using OrderPro.Modules.Assistant.Application.Turns.Queries;
using OrderPro.Modules.Assistant.Application.Messages.Queries;
using OrderPro.Modules.Assistant.Application.Memories.Queries;
using OrderPro.Modules.Assistant.Domain.Conversations;

namespace OrderPro.Modules.Assistant.Application.Turns.Queries.GetAgentTurn;

internal sealed class GetAgentTurnQueryHandler(IAgentTurnQueryRepository agentTurnRepository, IConversationQueryRepository conversationRepository)
    : IQueryHandler<GetAgentTurnQuery, AgentTurnStatusResponse>
{
    public async Task<Result<AgentTurnStatusResponse>> Handle(GetAgentTurnQuery request, CancellationToken cancellationToken)
    {
        AgentTurn? turn = await agentTurnRepository.GetTurnAsync(request.Id, cancellationToken);
        if (turn is null)
        {
            return Result.Failure<AgentTurnStatusResponse>(AssistantErrors.NotFound);
        }

        Conversation? conversation = await conversationRepository.GetConversationAsync(turn.ConversationId, cancellationToken);
        if (conversation is null || conversation.UserId != request.UserId)
        {
            return Result.Failure<AgentTurnStatusResponse>(AssistantErrors.NotFound);
        }

        return AgentTurnMapping.Map(turn);
    }
}
