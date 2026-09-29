using OrderPro.Modules.Notification.Domain.Deliveries;

namespace OrderPro.Modules.Notification.Application.Abstractions.Channels;

public interface IChannelSender
{
    NotificationChannel Channel { get; }

    Task<ProviderOutcome> SendAsync(Delivery delivery, CancellationToken cancellationToken = default);
}
