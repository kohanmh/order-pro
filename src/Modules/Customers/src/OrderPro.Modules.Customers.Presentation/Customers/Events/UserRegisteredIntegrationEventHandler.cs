using MediatR;
using OrderPro.BuildingBlocks.Application.EventBus;
using OrderPro.BuildingBlocks.Application.Exceptions;
using OrderPro.Modules.Customers.Application.Customers.Commands.RegisterUnverifiedCustomer;
using OrderPro.Modules.Identity.IntegrationEvents;

namespace OrderPro.Modules.Customers.Presentation.Customers.Events;

[IntegrationEventRoute(typeof(UserRegisteredIntegrationEvent), "identity", "customers.user-registered", "user-registered-integration-event", 1)]
internal sealed class UserRegisteredIntegrationEventHandler(ISender sender)
    : IntegrationEventHandler<UserRegisteredIntegrationEvent>
{
    public override async Task Handle(UserRegisteredIntegrationEvent integrationEvent, CancellationToken cancellationToken = default)
    {
        var command = new RegisterUnverifiedCustomerCommand(
            integrationEvent.Id, integrationEvent.UserId, integrationEvent.FirstName, integrationEvent.LastName);

        Result result = await sender.Send(command, cancellationToken);

        if (result.IsFailure)
        {
            throw new OrderProException(nameof(RegisterUnverifiedCustomerCommand), result.Error);
        }
    }
}
