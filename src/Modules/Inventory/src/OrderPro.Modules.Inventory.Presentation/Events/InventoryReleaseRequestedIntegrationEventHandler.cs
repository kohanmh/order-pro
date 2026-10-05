using MediatR;
using OrderPro.BuildingBlocks.Application.EventBus;
using OrderPro.BuildingBlocks.Application.Exceptions;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Inventory.Application.Reservations.Commands.ReleaseOrderStock;
using OrderPro.Modules.Inventory.IntegrationEvents;

namespace OrderPro.Modules.Inventory.Presentation.Events;

internal sealed class InventoryReleaseRequestedIntegrationEventHandler(ISender sender)
    : IntegrationEventHandler<InventoryReleaseRequestedIntegrationEvent>
{
    public override async Task Handle(
        InventoryReleaseRequestedIntegrationEvent integrationEvent,
        CancellationToken cancellationToken = default)
    {
        Result result = await sender.Send(
            new ReleaseOrderStockCommand(
                integrationEvent.OrderId,
                [.. integrationEvent.OrderItemIds]),
            cancellationToken);

        if (result.IsFailure)
        {
            throw new OrderProException(nameof(ReleaseOrderStockCommand), result.Error);
        }
    }
}
