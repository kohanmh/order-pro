using OrderPro.BuildingBlocks.Infrastructure.Data;
using OrderPro.Modules.Inventory.Domain.RouteReturns;
using OrderPro.Modules.Inventory.Infrastructure.Database;

namespace OrderPro.Modules.Inventory.Infrastructure.Inventory;

internal sealed class RouteReturnReceiptRepository(CommandRepositoryContext<InventoryDbContext> session) : GenericCommandRepository<RouteReturnReceipt, Guid, InventoryDbContext>(session), IRouteReturnReceiptCommandRepository
{
    public async Task<RouteReturnReceipt?> GetByIdempotencyKeyAsync(
        string key,
        CancellationToken cancellationToken = default) =>
        await FirstRelatedAsync<RouteReturnReceipt>(x => x.IdempotencyKey == key, cancellationToken, tracked: false);

    public async Task<decimal> GetReturnedQuantityAsync(
        Guid reservationId,
        Guid originalLotId,
        CancellationToken cancellationToken = default) =>
        await SumWhereAsync(x => x.ReservationId == reservationId && x.OriginalLotId == originalLotId, x => (decimal?)(x.SellableQuantity + x.DamagedQuantity), cancellationToken);

}
