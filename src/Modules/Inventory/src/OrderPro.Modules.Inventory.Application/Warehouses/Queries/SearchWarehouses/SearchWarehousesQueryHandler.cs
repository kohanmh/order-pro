using OrderPro.Modules.Inventory.Application.Warehouses.Queries;
using System.Data.Common;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Inventory.Domain.Warehouses;
using OrderPro.BuildingBlocks.Application.Pagination;

namespace OrderPro.Modules.Inventory.Application.Warehouses.Queries.SearchWarehouses;

internal sealed class SearchWarehousesQueryHandler(IWarehousesQueryRepository repository)
    : IQueryHandler<SearchWarehousesQuery, SearchWarehousesResponse>
{
    private const int DefaultLimit = 20;
    private const int MaxLimit = 100;

    public async Task<Result<SearchWarehousesResponse>> Handle(
        SearchWarehousesQuery request,
        CancellationToken cancellationToken)
    {
        (_, int limit, string normalizedSearch) = PagingNormalizer.Normalize(1, request.Limit, request.Search, DefaultLimit);

        var cursor = WarehouseSearchCursor.Decode(request.Cursor);
        if (!string.IsNullOrWhiteSpace(request.Cursor) && cursor is null)
        {
            return Result.Failure<SearchWarehousesResponse>(WarehouseErrors.InvalidCursor);
        }

        string? search = normalizedSearch.Length == 0 ? null : normalizedSearch;

        List<WarehouseRow> items = await repository.SearchWarehousesAsync(search, request.All ? null : cursor?.Name, request.All ? (Guid?)null : cursor?.Id, request.All ? MaxLimit : limit + 1, cancellationToken);

        if (request.All)
        {
            return new SearchWarehousesResponse(items.Select(Map).ToList(), null, false);
        }

        bool hasNextPage = items.Count > limit;
        if (hasNextPage)
        {
            items.RemoveAt(items.Count - 1);
        }

        WarehouseRow? last = items.LastOrDefault();
        string? nextCursor = hasNextPage && last is not null
            ? new WarehouseSearchCursor(last.Name, last.Id).Encode()
            : null;

        return new SearchWarehousesResponse(items.Select(Map).ToList(), nextCursor, hasNextPage);
    }

    private static SearchWarehouseResponse Map(WarehouseRow row) => new(row.Id, row.Name);

    internal sealed record WarehouseRow(Guid Id, string Name);
}
