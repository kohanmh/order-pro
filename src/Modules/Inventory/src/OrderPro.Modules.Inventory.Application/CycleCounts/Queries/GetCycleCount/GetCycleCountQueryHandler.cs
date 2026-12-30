using OrderPro.Modules.Inventory.Application.CycleCounts.Queries;
using OrderPro.Modules.Catalog.PublicApi;

namespace OrderPro.Modules.Inventory.Application.CycleCounts.Queries.GetCycleCount;

internal sealed class GetCycleCountQueryHandler(
    ICycleCountsQueryRepository repository,
    ICatalogProductDirectoryApi catalog)
    : IQueryHandler<GetCycleCountQuery, CycleCountDetailResponse>
{
    public async Task<Result<CycleCountDetailResponse>> Handle(
        GetCycleCountQuery request,
        CancellationToken cancellationToken)
    {

        CycleCountMapping.CountRow? header =
            await repository.GetCycleCountHeaderAsync(request.CycleCountId, cancellationToken);

        if (header is null)
        {
            return Result.Failure<CycleCountDetailResponse>(InventoryDocumentErrors.CycleCountNotFound(request.CycleCountId));
        }


        List<CountLineRow> lineRows = await repository.GetCycleCountLinesAsync(request.CycleCountId, cancellationToken);

        Guid[] productIds = [.. lineRows.Select(row => row.ProductId).Where(id => id != Guid.Empty).Distinct()];
        Dictionary<Guid, CatalogProductLookupItem> products = productIds.Length == 0
            ? []
            : (await catalog.LookupProductsAsync(productIds, cancellationToken))
                .Where(item => item.Id != Guid.Empty)
                .GroupBy(item => item.Id)
                .ToDictionary(group => group.Key, group => group.First());

        List<CycleCountLineResponse> lines =
        [
            .. lineRows.Select(row =>
            {
                products.TryGetValue(row.ProductId, out CatalogProductLookupItem? product);
                return new CycleCountLineResponse(
                    row.Id,
                    row.LotId,
                    row.CountedQuantity,
                    row.SystemQuantity,
                    row.VarianceQuantity,
                    row.Reason,
                    row.LotNumber,
                    new CycleCountNamedRef(row.ProductId, product?.Name ?? string.Empty));
            })
        ];

        return new CycleCountDetailResponse(CycleCountMapping.Map(header), lines);
    }

    internal sealed record CountLineRow(
        Guid Id,
        Guid LotId,
        decimal CountedQuantity,
        decimal? SystemQuantity,
        decimal? VarianceQuantity,
        string Reason,
        string LotNumber,
        Guid ProductId);
}
