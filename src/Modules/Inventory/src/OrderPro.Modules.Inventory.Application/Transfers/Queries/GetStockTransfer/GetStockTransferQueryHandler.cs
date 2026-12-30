using OrderPro.Modules.Inventory.Application.Transfers.Queries;
using OrderPro.Modules.Catalog.PublicApi;

namespace OrderPro.Modules.Inventory.Application.Transfers.Queries.GetStockTransfer;

internal sealed class GetStockTransferQueryHandler(
    ITransfersQueryRepository repository,
    ICatalogProductDirectoryApi catalog)
    : IQueryHandler<GetStockTransferQuery, StockTransferDetailResponse>
{
    public async Task<Result<StockTransferDetailResponse>> Handle(
        GetStockTransferQuery request,
        CancellationToken cancellationToken)
    {

        StockTransferMapping.TransferRow? header =
            await repository.GetStockTransferHeaderAsync(request.TransferId, cancellationToken);

        if (header is null)
        {
            return Result.Failure<StockTransferDetailResponse>(InventoryDocumentErrors.TransferNotFound(request.TransferId));
        }


        List<TransferLineRow> lineRows = await repository.GetStockTransferLinesAsync(request.TransferId, cancellationToken);

        Guid[] productIds = [.. lineRows.Select(row => row.ProductId).Where(id => id != Guid.Empty).Distinct()];
        Dictionary<Guid, CatalogProductLookupItem> products = productIds.Length == 0
            ? []
            : (await catalog.LookupProductsAsync(productIds, cancellationToken))
                .Where(item => item.Id != Guid.Empty)
                .GroupBy(item => item.Id)
                .ToDictionary(group => group.Key, group => group.First());

        List<StockTransferLineResponse> lines =
        [
            .. lineRows.Select(row =>
            {
                products.TryGetValue(row.ProductId, out CatalogProductLookupItem? product);
                return new StockTransferLineResponse(
                    row.Id,
                    row.ProductId,
                    row.LotId,
                    row.Quantity,
                    new StockTransferNamedRef(row.ProductId, product?.Name ?? string.Empty));
            })
        ];

        return new StockTransferDetailResponse(StockTransferMapping.Map(header), lines);
    }

    internal sealed record TransferLineRow(Guid Id, Guid ProductId, Guid? LotId, decimal Quantity);
}
