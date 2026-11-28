using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Assistant.Domain;
using OrderPro.Modules.Assistant.Domain.Conversations;

namespace OrderPro.Modules.Assistant.Application.Conversations.Queries.GetAssistantChat;

internal sealed class GetAssistantChatQueryHandler(IAssistantRepository store, IDateTimeProvider clock)
    : IQueryHandler<GetAssistantChatQuery, AssistantChatResponse>
{
    public async Task<Result<AssistantChatResponse>> Handle(
        GetAssistantChatQuery request,
        CancellationToken cancellationToken)
    {
        Conversation? conversation = await store.GetOpenConversationAsync(
            request.UserId,
            request.CustomerId,
            request.StoreId,
            cancellationToken);
        if (conversation is null)
        {
            return Result.Failure<AssistantChatResponse>(AssistantErrors.NotFound);
        }

        return await AssistantChatComposer.ComposeAsync(store, conversation, clock.UtcNow, cancellationToken);
    }
}
