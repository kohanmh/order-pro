using OrderPro.Modules.Inventory.Application.Movements.Queries;
using OrderPro.BuildingBlocks.Application.Pagination;

namespace OrderPro.Modules.Inventory.Application.Movements.Queries.GetInventoryOperations;

internal sealed class GetInventoryOperationsQueryHandler(IMovementsQueryRepository repository)
    : IQueryHandler<GetInventoryOperationsQuery, PaginatedResult<InventoryOperationItemResponse>>
{
    public async Task<Result<PaginatedResult<InventoryOperationItemResponse>>> Handle(
        GetInventoryOperationsQuery request,
        CancellationToken cancellationToken)
    {
        (int page, int pageSize, string term) = PagingNormalizer.Normalize(
            request.Page,
            request.PageSize,
            request.SearchTerm);
        string? search = term.Length == 0 ? null : term;

        var filter = new { Search = search };
        int totalCount = await repository.GetInventoryOperationsCountAsync(filter.Search, cancellationToken);


        List<InventoryOperationItemResponse> rows =
            await repository.GetInventoryOperationsRowsAsync(filter.Search, (page - 1) * pageSize, pageSize, cancellationToken);

        return new PaginatedResult<InventoryOperationItemResponse>(rows, page, pageSize, totalCount);
    }
}
