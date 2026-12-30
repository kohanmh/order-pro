using OrderPro.BuildingBlocks.Infrastructure.Data;
using OrderPro.Modules.Inventory.Domain.Stock;
using OrderPro.Modules.Inventory.Infrastructure.Database;

namespace OrderPro.Modules.Inventory.Infrastructure.Inventory;

internal sealed class StockReservationRepository(CommandRepositoryContext<InventoryDbContext> session) : GenericCommandRepository<StockReservation, Guid, InventoryDbContext>(session), IStockReservationCommandRepository
{
    public override async Task<StockReservation?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
        await FirstRelatedAsync<StockReservation>(x => x.Id == id, cancellationToken);

    public async Task<StockReservation?> GetByIdempotencyKeyAsync(
        string key,
        CancellationToken cancellationToken = default) =>
        await FirstRelatedAsync<StockReservation>(x => x.IdempotencyKey == key, cancellationToken);

    public async Task<IReadOnlyList<StockReservation>> GetActiveByOrderItemAsync(
        Guid orderItemId,
        CancellationToken cancellationToken = default) =>
        await LoadAsync(x => x.OrderItemId == orderItemId && x.Status == "active", cancellationToken);

    public async Task<IReadOnlyList<StockReservation>> GetCommittedByOrderItemAsync(
        Guid orderItemId,
        CancellationToken cancellationToken = default) =>
        await LoadAsync(x => x.OrderItemId == orderItemId && x.Status == "committed", cancellationToken);

    public async Task<IReadOnlyList<StockReservation>> GetExpiredActiveAsync(
        DateTime utcNow,
        int limit,
        CancellationToken cancellationToken = default) =>
        await LoadOrderedWhereAsync(x => x.Status == "active" && x.ExpiresAtUtc <= utcNow, x => x.ExpiresAtUtc, limit, cancellationToken);

}
