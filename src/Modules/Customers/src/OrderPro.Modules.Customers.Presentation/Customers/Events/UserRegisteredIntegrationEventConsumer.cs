using MassTransit;
using MediatR;
using OrderPro.BuildingBlocks.Application.Exceptions;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Customers.Application.Customers.Commands.CreateCustomer;
using OrderPro.Modules.Identity.IntegrationEvents;

namespace OrderPro.Modules.Customers.Presentation.Customers.Events;

public sealed class UserRegisteredIntegrationEventConsumer(ISender sender)
    : IConsumer<UserRegisteredIntegrationEvent>
{
    public async Task Consume(ConsumeContext<UserRegisteredIntegrationEvent> context)
    {
        var command = new CreateCustomerCommand(
                context.Message.UserId,
                "123",
                context.Message.FirstName,
                Guid.NewGuid().ToString(),
                context.Message.FirstName,
                context.Message.LastName, "", "", "", "", "", "", 0, null, true);

        Result result = await sender.Send(command, context.CancellationToken);

        if (result.IsFailure)
        {
            throw new OrderProException(nameof(CreateCustomerCommand), result.Error);
        }
    }
}
