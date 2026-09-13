using OrderPro.Modules.Ordering.Domain.Orders;
using OrderPro.Modules.Ordering.Infrastructure.Database;


namespace OrderPro.Modules.Ordering.Infrastructure.Orders;

internal sealed class OrderRepository(OrderingDbContext context) : IOrderRepository
{
    public async Task<Order?> GetAsync(Guid id, CancellationToken cancellationToken = default) =>
        await context.Orders.FindAsync([id], cancellationToken);

    public void Insert(Order order) => context.Orders.Add(order);

    public void Delete(Order order) => context.Orders.Remove(order);
}