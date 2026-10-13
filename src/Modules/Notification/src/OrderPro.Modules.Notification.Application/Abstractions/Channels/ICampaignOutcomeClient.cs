using OrderPro.Modules.Notification.Domain.Deliveries;

namespace OrderPro.Modules.Notification.Application.Abstractions.Channels;

public interface ICampaignOutcomeClient
{
    Task NotifyAsync(Delivery delivery, CancellationToken cancellationToken = default);
}
