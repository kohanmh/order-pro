using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Assistant.Application.Conversations.Queries.GetAssistantChat;
using OrderPro.Modules.Assistant.Domain;

namespace OrderPro.Modules.Assistant.Application.Memories.Queries.ListCustomerMemories;

internal sealed class ListCustomerMemoriesQueryHandler(IAssistantRepository store, IDateTimeProvider clock)
    : IQueryHandler<ListCustomerMemoriesQuery, IReadOnlyList<AssistantChatMemory>>
{
    public async Task<Result<IReadOnlyList<AssistantChatMemory>>> Handle(
        ListCustomerMemoriesQuery request,
        CancellationToken cancellationToken)
    {
        IReadOnlyList<CustomerMemory> items = await store.ListCustomerMemoriesAsync(
            request.CustomerId,
            request.StoreId,
            clock.UtcNow,
            cancellationToken);
        return items.Select(AssistantChatComposer.MapMemory).ToArray();
    }
}
