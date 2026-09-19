using MassTransit;
using MediatR;
using OrderPro.BuildingBlocks.Application.EventBus;
using OrderPro.BuildingBlocks.Application.Exceptions;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Customers.Application.Customers.Commands.CreateCustomer;
using OrderPro.Modules.Identity.IntegrationEvents;

namespace OrderPro.Modules.Customers.Presentation.Customers.Events;

internal sealed class UserRegisteredIntegrationEventHandler(ISender sender)
    : IntegrationEventHandler<UserRegisteredIntegrationEvent>
{
    public override async Task Handle(UserRegisteredIntegrationEvent integrationEvent, CancellationToken cancellationToken = default)
    {
        var command = new CreateCustomerCommand(
            integrationEvent.UserId,
            "123",
            integrationEvent.FirstName,
            Guid.NewGuid().ToString(),
            integrationEvent.FirstName,
            integrationEvent.LastName, "", "", "", "", "", "", 0, null, true);

        Result result = await sender.Send(command, cancellationToken);

        if (result.IsFailure)
        {
            throw new OrderProException(nameof(CreateCustomerCommand), result.Error);
        }
    }
}