using OrderPro.Modules.Assistant.Application.Conversations.Queries;
using OrderPro.Modules.Assistant.Application.Turns.Queries;
using OrderPro.Modules.Assistant.Application.Messages.Queries;
using OrderPro.Modules.Assistant.Application.Memories.Queries;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.Modules.Customers.PublicApi;
using OrderPro.Modules.Identity.PublicApi;

namespace OrderPro.Modules.Assistant.Application.Memories.Queries.ListMemories;

internal sealed class ListMemoriesQueryHandler(
    ICustomerMemoryQueryRepository customerMemoryRepository,
    ICustomerDirectoryApi customers,
    IIdentityUserDirectoryApi identity)
    : IQueryHandler<ListMemoriesQuery, PaginatedResult<ListedMemory>>
{
    public async Task<Result<PaginatedResult<ListedMemory>>> Handle(
        ListMemoriesQuery request,
        CancellationToken cancellationToken)
    {
        MemoryStatus? status = Enum.TryParse(request.Status, true, out MemoryStatus parsed) ? parsed : null;
        (int page, int pageSize, string term) = PagingNormalizer.Normalize(
            request.Page,
            request.PageSize,
            request.SearchTerm);
        string? search = term.Length == 0 ? null : term;

        Guid[] matchedCustomerIds = [];
        Guid[] matchedStoreIds = [];
        Guid[] matchedUserIds = [];
        if (search is not null)
        {
            Task<IReadOnlyList<Guid>> customersTask = customers.SearchCustomerIdsAsync(search, cancellationToken);
            Task<IReadOnlyList<Guid>> storesTask = customers.SearchStoreIdsAsync(search, cancellationToken);
            Task<IReadOnlyList<Guid>> usersTask = identity.SearchUserIdsAsync(search, cancellationToken);
            await Task.WhenAll(customersTask, storesTask, usersTask);
            matchedCustomerIds = [.. (await customersTask).Where(id => id != Guid.Empty).Distinct()];
            matchedStoreIds = [.. (await storesTask).Where(id => id != Guid.Empty).Distinct()];
            matchedUserIds = [.. (await usersTask).Where(id => id != Guid.Empty).Distinct()];
        }

        (IReadOnlyList<CustomerMemory> items, int total) = await customerMemoryRepository.SearchMemoriesAsync(
            page,
            pageSize,
            request.CustomerId,
            request.StoreId,
            status,
            search,
            matchedCustomerIds,
            matchedStoreIds,
            matchedUserIds,
            cancellationToken);
        return new PaginatedResult<ListedMemory>(
            items.Select(item => new ListedMemory(
                item.Id,
                item.UserId,
                item.CustomerId,
                item.StoreId,
                item.Category.ToString(),
                item.Content,
                item.Status.ToString())).ToList(),
            page,
            pageSize,
            total);
    }
}
