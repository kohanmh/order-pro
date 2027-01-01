using MediatR;
using OrderPro.BuildingBlocks.Application.EventBus;
using OrderPro.BuildingBlocks.Application.Exceptions;
using OrderPro.Modules.Inventory.IntegrationEvents;
using OrderPro.Modules.Ordering.Application.Orders.Commands.ApplyDistributorTransferStatus;

namespace OrderPro.Modules.Ordering.Application.Events;

[IntegrationEventRoute(typeof(DistributorOrderOutcomeUnknownIntegrationEvent), "inventory", "ordering.distributor-outcomeunknown", "distributor-order-outcomeunknown-integration-event", 1)]
internal sealed class DistributorOrderOutcomeUnknownIntegrationEventHandler(ISender sender)
    : IntegrationEventHandler<DistributorOrderOutcomeUnknownIntegrationEvent>
{
    public override async Task Handle(DistributorOrderOutcomeUnknownIntegrationEvent integrationEvent, CancellationToken cancellationToken = default)
    {
        Result result = await sender.Send(
            new ApplyDistributorTransferStatusCommand(
                integrationEvent.EventId,
                integrationEvent.OrderId,
                integrationEvent.VendorOrderId,
                integrationEvent.VendorBranchId,
                "OutcomeUnknown",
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
