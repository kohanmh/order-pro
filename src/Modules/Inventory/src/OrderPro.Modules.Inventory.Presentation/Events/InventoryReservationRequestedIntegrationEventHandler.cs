using MediatR;
using OrderPro.BuildingBlocks.Application.EventBus;
using OrderPro.BuildingBlocks.Application.Exceptions;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Inventory.Application.Reservations.Commands.ReserveOrderStock;
using OrderPro.Modules.Inventory.IntegrationEvents;

namespace OrderPro.Modules.Inventory.Presentation.Events;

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
