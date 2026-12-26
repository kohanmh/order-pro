using OrderPro.Modules.Assistant.Application.Conversations.Queries.GetAssistantChat;
using OrderPro.Modules.Customers.PublicApi;

namespace OrderPro.Modules.Assistant.Application.Memories.Queries.ListCustomerMemories;

internal sealed class ListCustomerMemoriesQueryHandler(
    IAssistantRepository store,
    ICustomerStoreAccessApi customers,
    IDateTimeProvider clock)
    : IQueryHandler<ListCustomerMemoriesQuery, IReadOnlyList<AssistantChatMemory>>
{
    public async Task<Result<IReadOnlyList<AssistantChatMemory>>> Handle(
        ListCustomerMemoriesQuery request,
        CancellationToken cancellationToken)
    {
        if (!await customers.IsStoreAccessibleAsync(
                request.UserId,
                request.CustomerId,
                request.StoreId,
                cancellationToken))
        {
            return Result.Failure<IReadOnlyList<AssistantChatMemory>>(AssistantErrors.Invalid);
        }

        IReadOnlyList<CustomerMemory> items = await store.ListCustomerMemoriesAsync(
            request.CustomerId,
            request.StoreId,
            clock.UtcNow,
            cancellationToken);
        return items.Select(AssistantChatComposer.MapMemory).ToArray();
    }
}
