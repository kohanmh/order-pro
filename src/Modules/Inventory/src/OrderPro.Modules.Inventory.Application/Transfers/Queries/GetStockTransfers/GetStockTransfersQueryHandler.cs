using OrderPro.Modules.Inventory.Application.Transfers.Queries;
using OrderPro.BuildingBlocks.Application.Pagination;

namespace OrderPro.Modules.Inventory.Application.Transfers.Queries.GetStockTransfers;

internal sealed class GetStockTransfersQueryHandler(ITransfersQueryRepository repository)
    : IQueryHandler<GetStockTransfersQuery, PaginatedResult<StockTransferResponse>>
{
    public async Task<Result<PaginatedResult<StockTransferResponse>>> Handle(
        GetStockTransfersQuery request,
        CancellationToken cancellationToken)
    {
        (int page, int pageSize, string term) = PagingNormalizer.Normalize(
            request.Page,
            request.PageSize,
            request.SearchTerm);
        string? search = term.Length == 0 ? null : term;

        var filter = new { request.Status, request.WarehouseId, Search = search };


        int totalCount = await repository.GetStockTransfersCountAsync(filter.Status, filter.WarehouseId, filter.Search, cancellationToken);


        List<StockTransferMapping.TransferRow> rows = await repository.GetStockTransfersRowsAsync(filter.Status, filter.WarehouseId, filter.Search, (page - 1) * pageSize, pageSize, cancellationToken);

        return new PaginatedResult<StockTransferResponse>(
            [.. rows.Select(row => StockTransferMapping.Map(row))],
            page,
            pageSize,
            totalCount);
    }
}
