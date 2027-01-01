using MediatR;
using OrderPro.BuildingBlocks.Application.EventBus;
using OrderPro.BuildingBlocks.Application.Exceptions;
using OrderPro.Modules.Customers.Application.Customers.Commands.CreateRegisteredCustomer;
using OrderPro.Modules.Identity.IntegrationEvents;

namespace OrderPro.Modules.Customers.Presentation.Customers.Events;

[IntegrationEventRoute(typeof(CustomerMobileConfirmedIntegrationEvent), "identity", "customers.mobile-confirmed", "customer-mobile-confirmed-integration-event", 1)]
internal sealed class CustomerMobileConfirmedIntegrationEventHandler(ISender sender)
    : IntegrationEventHandler<CustomerMobileConfirmedIntegrationEvent>
{
    public override async Task Handle(CustomerMobileConfirmedIntegrationEvent notification, CancellationToken cancellationToken = default)
    {
        Result result = await sender.Send(new CreateRegisteredCustomerCommand(
            notification.UserId, notification.FirstName, notification.LastName,
            notification.Mobile, notification.NationalCode), cancellationToken);

        if (result.IsFailure)
        {
            throw new OrderProException(nameof(CreateRegisteredCustomerCommand), result.Error);
        }
    }
}
