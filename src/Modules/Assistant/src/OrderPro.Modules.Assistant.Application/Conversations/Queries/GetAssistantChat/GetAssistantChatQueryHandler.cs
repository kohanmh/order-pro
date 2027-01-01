using OrderPro.Modules.Assistant.Application.Conversations.Queries;
using OrderPro.Modules.Assistant.Application.Turns.Queries;
using OrderPro.Modules.Assistant.Application.Messages.Queries;
using OrderPro.Modules.Assistant.Application.Memories.Queries;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Assistant.Domain;
using OrderPro.Modules.Assistant.Domain.Conversations;

namespace OrderPro.Modules.Assistant.Application.Conversations.Queries.GetAssistantChat;

internal sealed class GetAssistantChatQueryHandler(IAgentTurnQueryRepository agentTurnRepository, IConversationQueryRepository conversationRepository, IConversationMessageQueryRepository conversationMessageRepository, ICustomerMemoryQueryRepository customerMemoryRepository, IDateTimeProvider clock)
    : IQueryHandler<GetAssistantChatQuery, AssistantChatResponse>
{
    public async Task<Result<AssistantChatResponse>> Handle(
        GetAssistantChatQuery request,
        CancellationToken cancellationToken)
    {
        Conversation? conversation = await conversationRepository.GetOpenConversationAsync(
            request.UserId,
            request.CustomerId,
            request.StoreId,
            cancellationToken);
        if (conversation is null)
        {
            return Result.Failure<AssistantChatResponse>(AssistantErrors.NotFound);
        }

        return await AssistantChatComposer.ComposeAsync(agentTurnRepository, conversationMessageRepository, customerMemoryRepository, conversation, clock.UtcNow, cancellationToken);
    }
}
