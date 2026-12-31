using OrderPro.Modules.Notification.Domain.Deliveries;

namespace OrderPro.Modules.Notification.Application.Abstractions.Data;

public interface IDeliveryLease
{
    Task<IReadOnlyList<Delivery>> ClaimDueAsync(int take, DateTime now, CancellationToken cancellationToken = default);
}