using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Ordering.Domain.Orders;

namespace OrderPro.Modules.Ordering.Application.Abstractions.Data;

public interface IDistributorVendorOrderStatusRepository : IGenericCommandRepository<DistributorVendorOrderStatus, Guid>
{


    Task<bool> HasProcessedEventAsync(Guid eventId, CancellationToken cancellationToken = default);
}
