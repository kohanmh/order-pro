using OrderPro.Modules.Inventory.Application.Lots.Queries;
using OrderPro.Modules.Catalog.PublicApi;
using OrderPro.Modules.Inventory.Application.Lots.Queries.GetLots;
using OrderPro.Modules.Inventory.Domain.Lots;

namespace OrderPro.Modules.Inventory.Application.Lots.Queries.GetLot;

internal sealed class GetLotQueryHandler(
    ILotsQueryRepository repository,
    ICatalogProductDirectoryApi catalog)
    : IQueryHandler<GetLotQuery, InventoryLotResponse>
{
    public async Task<Result<InventoryLotResponse>> Handle(GetLotQuery request, CancellationToken cancellationToken)
    {

        InventoryLotMapping.LotRow? row = await repository.GetLotAsync(request.LotId, cancellationToken);

        if (row is null)
        {
            return Result.Failure<InventoryLotResponse>(InventoryLotErrors.NotFound(request.LotId));
        }

        IReadOnlyDictionary<Guid, string> productNames = await InventoryLotMapping.LoadProductNamesAsync(
            catalog,
            [row.ProductId],
            cancellationToken);

        return InventoryLotMapping.Map(row, productNames);
    }
}
