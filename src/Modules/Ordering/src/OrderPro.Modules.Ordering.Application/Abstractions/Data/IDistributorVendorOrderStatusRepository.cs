using OrderPro.Modules.Ordering.Domain.Orders;

namespace OrderPro.Modules.Ordering.Application.Abstractions.Data;

public interface IDistributorVendorOrderStatusRepository
{
    Task<DistributorVendorOrderStatus?> GetAsync(Guid vendorOrderId, CancellationToken cancellationToken = default);

    Task<bool> HasProcessedEventAsync(Guid eventId, CancellationToken cancellationToken = default);

    void Insert(DistributorVendorOrderStatus status);

    void MarkProcessed(Guid eventId, DateTime processedAtUtc);
}
