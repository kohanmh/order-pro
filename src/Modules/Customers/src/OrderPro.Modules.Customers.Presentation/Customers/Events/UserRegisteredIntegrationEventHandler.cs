using System.Globalization;
using System.Security.Cryptography;
using MediatR;
using OrderPro.BuildingBlocks.Application.EventBus;
using OrderPro.BuildingBlocks.Application.Exceptions;
using OrderPro.Modules.Customers.Application.Customers.Commands.CreateCustomer;
using OrderPro.Modules.Identity.IntegrationEvents;

namespace OrderPro.Modules.Customers.Presentation.Customers.Events;

internal sealed class UserRegisteredIntegrationEventHandler(ISender sender)
    : IntegrationEventHandler<UserRegisteredIntegrationEvent>
{
    public override async Task Handle(UserRegisteredIntegrationEvent integrationEvent, CancellationToken cancellationToken = default)
    {
        int number = RandomNumberGenerator.GetInt32(1, 999_999);

        var command = new CreateCustomerCommand(
            integrationEvent.UserId,
            Convert.ToString(number, CultureInfo.InvariantCulture),
            integrationEvent.FirstName,
            Guid.NewGuid().ToString(),
            Convert.ToString(number, CultureInfo.InvariantCulture),
            Convert.ToString(number, CultureInfo.InvariantCulture),
            integrationEvent.FirstName,
            integrationEvent.LastName, "", "", "", "", "", "", 0, null,null, false);

        Result result = await sender.Send(command, cancellationToken);

        if (result.IsFailure)
        {
            throw new OrderProException(nameof(CreateCustomerCommand), result.Error);
        }
    }
}