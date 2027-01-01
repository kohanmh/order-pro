using OrderPro.Modules.Assistant.Application.Conversations.Queries;
using OrderPro.Modules.Assistant.Application.Turns.Queries;
using OrderPro.Modules.Assistant.Application.Messages.Queries;
using OrderPro.Modules.Assistant.Application.Memories.Queries;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.Modules.Assistant.Application.Conversations.Queries.GetAssistantChat;
using OrderPro.Modules.Customers.PublicApi;

namespace OrderPro.Modules.Assistant.Application.Memories.Queries.ListCustomerMemories;

internal sealed class ListCustomerMemoriesQueryHandler(
    ICustomerMemoryQueryRepository customerMemoryRepository,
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

        IReadOnlyList<CustomerMemory> items = await customerMemoryRepository.ListCustomerMemoriesAsync(
            request.CustomerId,
            request.StoreId,
            clock.UtcNow,
            cancellationToken);
        AssistantChatMemory[] mapped = [.. items.Select(AssistantChatComposer.MapMemory)];
        (_, _, string term) = PagingNormalizer.Normalize(1, 1, request.SearchTerm);
        if (term.Length == 0)
        {
            return mapped;
        }

        return mapped
            .Where(item =>
                item.Id.ToString().Contains(term, StringComparison.OrdinalIgnoreCase)
                || item.Category.Contains(term, StringComparison.OrdinalIgnoreCase)
                || item.Value.Contains(term, StringComparison.OrdinalIgnoreCase)
                || item.Status.Contains(term, StringComparison.OrdinalIgnoreCase))
            .ToArray();
    }
}
