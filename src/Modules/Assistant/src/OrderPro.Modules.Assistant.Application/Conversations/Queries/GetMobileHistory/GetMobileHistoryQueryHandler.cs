using OrderPro.Modules.Assistant.Application.Conversations.Queries;
using OrderPro.Modules.Assistant.Application.Turns.Queries;
using OrderPro.Modules.Assistant.Application.Messages.Queries;
using OrderPro.Modules.Assistant.Application.Memories.Queries;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Assistant.Domain;
using OrderPro.Modules.Assistant.Domain.Conversations;

namespace OrderPro.Modules.Assistant.Application.Conversations.Queries.GetMobileHistory;

internal sealed class GetMobileHistoryQueryHandler(IAgentTurnQueryRepository agentTurnRepository, IConversationQueryRepository conversationRepository, IConversationMessageQueryRepository conversationMessageRepository)
    : IQueryHandler<GetMobileHistoryQuery, MobileHistoryResponse>
{
    public async Task<Result<MobileHistoryResponse>> Handle(
        GetMobileHistoryQuery request,
        CancellationToken cancellationToken)
    {
        Conversation? conversation = await conversationRepository.GetConversationAsync(request.ConversationId, cancellationToken);
        if (conversation is null)
        {
            return Result.Failure<MobileHistoryResponse>(AssistantErrors.NotFound);
        }

        Result scope = conversation.EnsureScope(request.UserId, request.CustomerId, request.StoreId);
        if (scope.IsFailure)
        {
            return Result.Failure<MobileHistoryResponse>(scope.Error);
        }

        IReadOnlyList<ConversationMessage> messages = await conversationMessageRepository.ListMessagesForConversationAsync(
            conversation.Id,
            200,
            cancellationToken);
        IReadOnlyList<AgentTurn> turns = await agentTurnRepository.ListTurnsForConversationAsync(conversation.Id, cancellationToken);
        HashSet<Guid> hiddenTurns = [.. turns
            .Where(item => item.Status == TurnStatus.Failed)
            .Select(item => item.Id)];
        return new MobileHistoryResponse(
            conversation.Id,
            conversation.CustomerId,
            conversation.StoreId,
            messages
                .Where(item => item.Role is MessageRole.User or MessageRole.Assistant)
                .Where(item => item.TurnId is null || !hiddenTurns.Contains(item.TurnId.Value))
                .Select(item => new MobileHistoryMessage(
                    item.Id,
                    item.Role.ToString(),
                    item.Body,
                    item.CreatedAtUtc,
                    item.ToolName))
                .ToArray());
    }
}
