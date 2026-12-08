using OrderPro.Modules.Ordering.Domain.Orders;
using OrderPro.Modules.Ordering.Domain.Orders.OrderVolumeGiftDecisions;
using Microsoft.EntityFrameworkCore;
using OrderPro.Modules.Ordering.Infrastructure.Database;

namespace OrderPro.Modules.Ordering.Infrastructure.Orders;

internal sealed class OrderRepository(OrderingDbContext context) : IOrderRepository
{
    public Task<Order?> GetAsync(Guid id, CancellationToken cancellationToken = default) =>
        context.Orders
            .Include(x => x.Lines)
            .Include(x => x.StatusHistory)
            .Include(x => x.VendorOrders)
            .FirstOrDefaultAsync(x => x.Id == id, cancellationToken);

    public Task<Order?> GetOwnedAsync(Guid userId, Guid id, CancellationToken cancellationToken = default) =>
        context.Orders
            .Include(x => x.Lines)
            .FirstOrDefaultAsync(x => x.Id == id && x.UserId == userId, cancellationToken);

    public async Task<IReadOnlyList<Order>> ListOwnedAsync(
        Guid userId,
        Guid? customerId,
        Guid? storeId,
        CancellationToken cancellationToken = default)
    {
        IQueryable<Order> query = context.Orders.AsNoTracking().Where(x => x.UserId == userId);
        if (customerId.HasValue)
        {
            query = query.Where(x => x.CustomerId == customerId.Value);
        }

        if (storeId.HasValue)
        {
            query = query.Where(x => x.StoreId == storeId.Value);
        }

        return await query.OrderByDescending(x => x.CreatedAtUtc).ToListAsync(cancellationToken);
    }

    public Task<bool> ExistsAsync(Guid id, CancellationToken cancellationToken = default) =>
        context.Orders.AnyAsync(x => x.Id == id, cancellationToken);

    public void Insert(Order order) => context.Orders.Add(order);

    public void InsertVolumeGiftDecision(OrderVolumeGiftDecision decision) =>
        context.OrderVolumeGiftDecisions.Add(decision);

    public void Delete(Order order) => context.Orders.Remove(order);
}
