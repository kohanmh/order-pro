using Microsoft.EntityFrameworkCore;
using OrderPro.Modules.Ordering.Application.Abstractions.Data;
using OrderPro.Modules.Ordering.Domain.Orders;
using OrderPro.Modules.Ordering.Infrastructure.Database;

namespace OrderPro.Modules.Ordering.Infrastructure.Orders;

internal sealed class DistributorVendorOrderStatusRepository(OrderingDbContext context) : IDistributorVendorOrderStatusRepository
{
    public Task<DistributorVendorOrderStatus?> GetAsync(Guid vendorOrderId, CancellationToken cancellationToken = default) =>
        context.DistributorVendorOrderStatuses.FirstOrDefaultAsync(x => x.VendorOrderId == vendorOrderId, cancellationToken);

    public Task<bool> HasProcessedEventAsync(Guid eventId, CancellationToken cancellationToken = default) =>
        context.DistributorTransferInbox.AnyAsync(x => x.EventId == eventId, cancellationToken);

    public void Insert(DistributorVendorOrderStatus status) =>
        context.DistributorVendorOrderStatuses.Add(status);

    public void MarkProcessed(Guid eventId, DateTime processedAtUtc) =>
        context.DistributorTransferInbox.Add(new DistributorTransferInboxEntry
        {
            EventId = eventId,
            ProcessedAtUtc = processedAtUtc
        });
}
