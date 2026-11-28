using OrderPro.Modules.Ordering.Domain.DeliveryAssignments.DeliveryStatusHistories;
using Microsoft.EntityFrameworkCore;
using OrderPro.Modules.Ordering.Infrastructure.Database;

namespace OrderPro.Modules.Ordering.Infrastructure.Delivery;

internal sealed class DeliveryStatusHistoryRepository(OrderingDbContext context) : IDeliveryStatusHistoryRepository
{
    public Task<DeliveryStatusHistory?> GetByOperationAsync(
        string clientOperationId,
        CancellationToken cancellationToken = default) =>
        context.DeliveryStatusHistory.AsNoTracking()
            .FirstOrDefaultAsync(x => x.ClientOperationId == clientOperationId, cancellationToken);

    public void Insert(DeliveryStatusHistory history) => context.DeliveryStatusHistory.Add(history);
}
