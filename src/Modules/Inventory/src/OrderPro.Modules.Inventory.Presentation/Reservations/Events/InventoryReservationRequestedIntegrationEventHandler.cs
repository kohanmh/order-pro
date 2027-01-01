using OrderPro.BuildingBlocks.Application.EventBus;
using OrderPro.BuildingBlocks.Application.Exceptions;
using OrderPro.Modules.Inventory.Application.Reservations.Commands.ReserveOrderStock;
using OrderPro.Modules.Inventory.IntegrationEvents;

namespace OrderPro.Modules.Inventory.Presentation.Events;

[IntegrationEventRoute(typeof(InventoryReservationRequestedIntegrationEvent), "ordering", "inventory.reservation-requested", "inventory-reservation-requested-integration-event", 1)]
internal sealed class InventoryReservationRequestedIntegrationEventHandler(ISender sender)
    : IntegrationEventHandler<InventoryReservationRequestedIntegrationEvent>
{
    public override async Task Handle(
        InventoryReservationRequestedIntegrationEvent integrationEvent,
        CancellationToken cancellationToken = default)
    {
        Result result = await sender.Send(
            new ReserveOrderStockCommand(
                integrationEvent.OrderId,
                [.. integrationEvent.Items.Select(item => new ReserveOrderStockItem(
                    item.ProductId,
                    item.Quantity,
                    item.OrderItemId,
                    item.VendorBranchId))]),
            cancellationToken);

        if (result.IsFailure)
        {
            throw new OrderProException(nameof(ReserveOrderStockCommand), result.Error);
        }
    }
}
