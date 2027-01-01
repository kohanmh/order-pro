using OrderPro.Modules.Assistant.Application.Conversations.Queries;
using OrderPro.Modules.Assistant.Application.Turns.Queries;
using OrderPro.Modules.Assistant.Application.Messages.Queries;
using OrderPro.Modules.Assistant.Application.Memories.Queries;
using OrderPro.Modules.Assistant.Domain.Conversations;

namespace OrderPro.Modules.Assistant.Application.Turns.Queries.GetTurnTools;

internal sealed class GetTurnToolsQueryHandler(IAgentTurnQueryRepository agentTurnRepository, IConversationQueryRepository conversationRepository, IConversationMessageQueryRepository conversationMessageRepository)
    : IQueryHandler<GetTurnToolsQuery, TurnToolsResponse>
{
    public async Task<Result<TurnToolsResponse>> Handle(GetTurnToolsQuery request, CancellationToken cancellationToken)
    {
        AgentTurn? turn = await agentTurnRepository.GetTurnAsync(request.Id, cancellationToken);
        if (turn is null)
        {
            return Result.Failure<TurnToolsResponse>(AssistantErrors.NotFound);
        }

        Conversation? conversation = await conversationRepository.GetConversationAsync(turn.ConversationId, cancellationToken);
        if (conversation is null || conversation.UserId != request.UserId)
        {
            return Result.Failure<TurnToolsResponse>(AssistantErrors.NotFound);
        }

        IReadOnlyList<ConversationMessage> messages = await conversationMessageRepository.ListMessagesForConversationAsync(
            conversation.Id,
            400,
            cancellationToken);
        TurnToolCall[] tools = messages
            .Where(item => item.TurnId == turn.Id && item.Role == MessageRole.Tool)
            .Select(item => new TurnToolCall(
                item.ToolName ?? string.Empty,
                item.ToolArgumentsJson ?? "{}",
                item.ToolResultJson ?? item.Body))
            .ToArray();
        return new TurnToolsResponse(turn.Id, turn.RequestId, tools);
    }
}
