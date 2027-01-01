using MediatR;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Application.EventBus;
using OrderPro.BuildingBlocks.Application.Exceptions;
using OrderPro.Modules.Ordering.Application.Orders.Commands.CompleteOrder;
using OrderPro.Modules.Ordering.IntegrationEvents;

namespace OrderPro.Modules.Ordering.Application.Events;

[IntegrationEventRoute(typeof(OrderCompletionRequestedIntegrationEvent), "ordering", "ordering.completion-requested", "order-completion-requested-integration-event", 1)]
internal sealed class OrderCompletionRequestedIntegrationEventHandler(ISender sender)
    : IntegrationEventHandler<OrderCompletionRequestedIntegrationEvent>
{
    public override async Task Handle(
        OrderCompletionRequestedIntegrationEvent integrationEvent,
        CancellationToken cancellationToken = default)
    {
        Result result = await sender.Send(
            new CompleteOrderCommand(integrationEvent.OrderId),
            cancellationToken);

        if (result.IsFailure)
        {
            throw new OrderProException(nameof(CompleteOrderCommand), result.Error);
        }
    }
}
