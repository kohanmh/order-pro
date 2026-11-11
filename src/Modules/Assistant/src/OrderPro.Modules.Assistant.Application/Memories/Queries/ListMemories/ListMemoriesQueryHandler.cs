using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Assistant.Application.Assistant;
using OrderPro.Modules.Assistant.Domain;

namespace OrderPro.Modules.Assistant.Application.Memories.Queries.ListMemories;

internal sealed class ListMemoriesQueryHandler(IAssistantRepository store)
    : IQueryHandler<ListMemoriesQuery, PaginatedAssistantResult<ListedMemory>>
{
    public async Task<Result<PaginatedAssistantResult<ListedMemory>>> Handle(
        ListMemoriesQuery request,
        CancellationToken cancellationToken)
    {
        MemoryStatus? status = Enum.TryParse(request.Status, true, out MemoryStatus parsed) ? parsed : null;
        (int page, int pageSize, _) = PagingNormalizer.Normalize(request.Page, request.PageSize, string.Empty);
        (IReadOnlyList<CustomerMemory> items, int total) = await store.SearchMemoriesAsync(
            page,
            pageSize,
            request.CustomerId,
            request.StoreId,
            status,
            cancellationToken);
        return new PaginatedAssistantResult<ListedMemory>(
            items.Select(item => new ListedMemory(
                item.Id,
                item.UserId,
                item.CustomerId,
                item.StoreId,
                item.Category.ToString(),
                item.Content,
                item.Status.ToString())).ToArray(),
            total,
            page,
            pageSize);
    }
}
