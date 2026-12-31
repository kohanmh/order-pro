using OrderPro.BuildingBlocks.Infrastructure.Data;
using OrderPro.Modules.Ordering.Domain.Orders;
using OrderPro.Modules.Ordering.Domain.Orders.OrderVolumeGiftDecisions;
using OrderPro.Modules.Ordering.Infrastructure.Database;

namespace OrderPro.Modules.Ordering.Infrastructure.Orders;

internal sealed class OrderCommandRepository(CommandRepositoryContext<OrderingDbContext> context) : GenericCommandRepository<Order, Guid, OrderingDbContext>(context), IOrderCommandRepository
{
    public override Task<Order?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
        LoadFirstWithAsync(x => x.Id == id, cancellationToken, x => x.Lines, x => x.StatusHistory, x => x.VendorOrders);

    public Task<Order?> GetOwnedAsync(Guid userId, Guid id, CancellationToken cancellationToken = default) =>
        LoadWithAsync(x => x.Id == id && x.UserId == userId, x => x.Lines, cancellationToken);

    public async Task<IReadOnlyList<Order>> ListOwnedAsync(
        Guid userId,
        Guid? customerId,
        Guid? storeId,
        CancellationToken cancellationToken = default)
    {
        return await LoadRelatedOrderedAsync<Order, DateTime>(x => x.UserId == userId && (!customerId.HasValue || x.CustomerId == customerId) && (!storeId.HasValue || x.StoreId == storeId), x => x.CreatedAtUtc, true, false, cancellationToken);
    }

    public Task<bool> ExistsAsync(Guid id, CancellationToken cancellationToken = default) =>
        ExistsRelatedAsync<Order>(x => x.Id == id, cancellationToken);

    public void InsertVolumeGiftDecision(OrderVolumeGiftDecision decision) =>
        AddRelated(decision);

    public Task<bool> OrderLineExistsAsync(Guid orderLineId, CancellationToken cancellationToken) =>
        ExistsRelatedAsync<Order>(order => order.Lines.Any(line => line.Id == orderLineId), cancellationToken);

    public Task<bool> MatchesOrderPriceAsync(Guid orderLineId, Guid productId, long unitPriceMinorUnits, CancellationToken cancellationToken) =>
        ExistsRelatedAsync<Order>(order => order.Lines.Any(line => line.Id == orderLineId && line.ProductId == productId && line.UnitPriceMinorUnits == unitPriceMinorUnits), cancellationToken);
    public async Task<Guid?> FindDiscountReservationAsync(Guid orderId, CancellationToken cancellationToken) =>
        (await ProjectRelatedAsync<Order, Guid?>(order => order.Id == orderId, order => order.DiscountReservationId, cancellationToken)).SingleOrDefault();
}