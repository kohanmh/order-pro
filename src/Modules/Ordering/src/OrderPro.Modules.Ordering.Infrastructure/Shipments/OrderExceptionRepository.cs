using OrderPro.Modules.Ordering.Domain.OrderExceptions;
using Microsoft.EntityFrameworkCore;
using OrderPro.Modules.Ordering.Infrastructure.Database;

namespace OrderPro.Modules.Ordering.Infrastructure.Shipments;

internal sealed class OrderExceptionRepository(OrderingDbContext context) : IOrderExceptionRepository
{
    public async Task<IReadOnlyList<OrderException>> ListAsync(CancellationToken cancellationToken = default) =>
        await context.OrderExceptions.AsNoTracking().Take(250).ToListAsync(cancellationToken);

    public void Insert(OrderException exception) => context.OrderExceptions.Add(exception);
}
