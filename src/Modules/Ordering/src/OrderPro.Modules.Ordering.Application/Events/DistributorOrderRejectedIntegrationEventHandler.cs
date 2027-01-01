using MediatR;
using OrderPro.BuildingBlocks.Application.EventBus;
using OrderPro.BuildingBlocks.Application.Exceptions;
using OrderPro.Modules.Inventory.IntegrationEvents;
using OrderPro.Modules.Ordering.Application.Orders.Commands.ApplyDistributorTransferStatus;

namespace OrderPro.Modules.Ordering.Application.Events;

[IntegrationEventRoute(typeof(DistributorOrderRejectedIntegrationEvent), "inventory", "ordering.distributor-rejected", "distributor-order-rejected-integration-event", 1)]
internal sealed class DistributorOrderRejectedIntegrationEventHandler(ISender sender)
    : IntegrationEventHandler<DistributorOrderRejectedIntegrationEvent>
{
    public override async Task Handle(DistributorOrderRejectedIntegrationEvent integrationEvent, CancellationToken cancellationToken = default)
    {
        Result result = await sender.Send(
            new ApplyDistributorTransferStatusCommand(
                integrationEvent.EventId,
                integrationEvent.OrderId,
                integrationEvent.VendorOrderId,
                integrationEvent.VendorBranchId,
                "Rejected",
                integrationEvent.ExternalOrderId,
                integrationEvent.ExternalInvoiceId,
                integrationEvent.ExternalInvoiceNumber,
                integrationEvent.ExternalStatusCode,
                true),
            cancellationToken);
        if (result.IsFailure)
        {
            throw new OrderProException(nameof(ApplyDistributorTransferStatusCommand), result.Error);
        }
    }
}
