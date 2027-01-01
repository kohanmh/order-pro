using MediatR;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Application.EventBus;
using OrderPro.BuildingBlocks.Application.Exceptions;
using OrderPro.Modules.Ordering.Application.Orders.Commands.CancelOrder;
using OrderPro.Modules.Ordering.IntegrationEvents;

namespace OrderPro.Modules.Ordering.Application.Events;

[IntegrationEventRoute(typeof(OrderCancellationRequestedIntegrationEvent), "ordering", "ordering.cancellation-requested", "order-cancellation-requested-integration-event", 1)]
internal sealed class OrderCancellationRequestedIntegrationEventHandler(ISender sender)
    : IntegrationEventHandler<OrderCancellationRequestedIntegrationEvent>
{
    public override async Task Handle(
        OrderCancellationRequestedIntegrationEvent integrationEvent,
        CancellationToken cancellationToken = default)
    {
        Result result = await sender.Send(
            new CancelOrderCommand(
                integrationEvent.OrderId,
                integrationEvent.Reason),
            cancellationToken);

        if (result.IsFailure)
        {
            throw new OrderProException(nameof(CancelOrderCommand), result.Error);
        }
    }
}
