using Microsoft.EntityFrameworkCore;
using OrderPro.Modules.Inventory.Domain.Stock;
using OrderPro.Modules.Inventory.Infrastructure.Database;

namespace OrderPro.Modules.Inventory.Infrastructure.Inventory;

internal sealed class StockReservationRepository(InventoryDbContext context) : IStockReservationRepository
{
    public async Task<StockReservation?> GetAsync(Guid id, CancellationToken cancellationToken = default) =>
        await context.StockReservations.FirstOrDefaultAsync(x => x.Id == id, cancellationToken);

    public async Task<StockReservation?> GetByIdempotencyKeyAsync(
        string key,
        CancellationToken cancellationToken = default) =>
        await context.StockReservations.FirstOrDefaultAsync(x => x.IdempotencyKey == key, cancellationToken);

    public async Task<IReadOnlyList<StockReservation>> GetActiveByOrderItemAsync(
        Guid orderItemId,
        CancellationToken cancellationToken = default) =>
        await context.StockReservations
            .Where(x => x.OrderItemId == orderItemId && x.Status == "active")
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<StockReservation>> GetCommittedByOrderItemAsync(
        Guid orderItemId,
        CancellationToken cancellationToken = default) =>
        await context.StockReservations
            .Where(x => x.OrderItemId == orderItemId && x.Status == "committed")
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<StockReservation>> GetExpiredActiveAsync(
        DateTime utcNow,
        int limit,
        CancellationToken cancellationToken = default) =>
        await context.StockReservations
            .Where(x => x.Status == "active" && x.ExpiresAtUtc <= utcNow)
            .OrderBy(x => x.ExpiresAtUtc)
            .Take(limit)
            .ToListAsync(cancellationToken);

    public void Insert(StockReservation reservation) => context.StockReservations.Add(reservation);
}
