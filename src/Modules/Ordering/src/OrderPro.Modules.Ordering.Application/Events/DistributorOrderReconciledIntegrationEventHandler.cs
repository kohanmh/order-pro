using MediatR;
using OrderPro.BuildingBlocks.Application.EventBus;
using OrderPro.BuildingBlocks.Application.Exceptions;
using OrderPro.Modules.Inventory.IntegrationEvents;
using OrderPro.Modules.Ordering.Application.Orders.Commands.ApplyDistributorTransferStatus;

namespace OrderPro.Modules.Ordering.Application.Events;

[IntegrationEventRoute(typeof(DistributorOrderReconciledIntegrationEvent), "inventory", "ordering.distributor-reconciled", "distributor-order-reconciled-integration-event", 1)]
internal sealed class DistributorOrderReconciledIntegrationEventHandler(ISender sender)
    : IntegrationEventHandler<DistributorOrderReconciledIntegrationEvent>
{
    public override async Task Handle(DistributorOrderReconciledIntegrationEvent integrationEvent, CancellationToken cancellationToken = default)
    {
        Result result = await sender.Send(
            new ApplyDistributorTransferStatusCommand(
                integrationEvent.EventId,
                integrationEvent.OrderId,
                integrationEvent.VendorOrderId,
                integrationEvent.VendorBranchId,
                "Reconciled",
                integrationEvent.ExternalOrderId,
                integrationEvent.ExternalInvoiceId,
                integrationEvent.ExternalInvoiceNumber,
                integrationEvent.ExternalStatusCode,
                false),
            cancellationToken);
        if (result.IsFailure)
        {
            throw new OrderProException(nameof(ApplyDistributorTransferStatusCommand), result.Error);
        }
    }
}
