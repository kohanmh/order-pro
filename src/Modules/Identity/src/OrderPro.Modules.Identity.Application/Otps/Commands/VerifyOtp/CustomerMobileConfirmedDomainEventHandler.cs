using OrderPro.BuildingBlocks.Application.EventBus;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.Modules.Identity.Domain.Users.Events;
using OrderPro.Modules.Identity.IntegrationEvents;

namespace OrderPro.Modules.Identity.Application.Otps.Commands.VerifyOtp;

internal sealed class CustomerMobileConfirmedDomainEventHandler(IEventBus bus)
    : DomainEventHandler<CustomerMobileConfirmedDomainEvent>
{
    public override Task Handle(CustomerMobileConfirmedDomainEvent notification, CancellationToken cancellationToken = default) =>
        bus.PublishAsync(new CustomerMobileConfirmedIntegrationEvent(
            notification.Id, notification.OccurredOnUtc, notification.UserId,
            notification.FirstName, notification.LastName, notification.Mobile, notification.NationalCode),
            cancellationToken);
}
