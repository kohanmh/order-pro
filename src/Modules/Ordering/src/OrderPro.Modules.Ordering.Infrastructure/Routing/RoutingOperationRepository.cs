using OrderPro.Modules.Ordering.Domain.RoutingOperations;
using Microsoft.EntityFrameworkCore;
using OrderPro.Modules.Ordering.Infrastructure.Database;

namespace OrderPro.Modules.Ordering.Infrastructure.Routing;

internal sealed class RoutingOperationRepository(OrderingDbContext context) : IRoutingOperationRepository
{
    public Task<RoutingOperation?> GetAsync(
        string operation,
        string idempotencyKey,
        CancellationToken cancellationToken = default) =>
        context.RoutingOperations.AsNoTracking()
            .FirstOrDefaultAsync(
                x => x.Operation == operation && x.IdempotencyKey == idempotencyKey,
                cancellationToken);

    public void Insert(RoutingOperation operation) => context.RoutingOperations.Add(operation);
}
