using OrderPro.Modules.Finance.Application.Abstractions.Data;
using MediatR;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.EventBus;
using OrderPro.BuildingBlocks.Application.Exceptions;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Finance.Application.Invoices;
using OrderPro.Modules.Finance.Application.Invoices.Commands.IssueInvoice;
using OrderPro.Modules.Finance.Application.Invoices.Commands.RecordInvoiceIssuanceFailure;
using OrderPro.Modules.Finance.IntegrationEvents;

namespace OrderPro.Modules.Finance.Presentation.Events;

[IntegrationEventRoute(typeof(InvoiceIssuanceRequestedIntegrationEvent), "ordering", "finance.invoice-issuance-requested", "invoice-issuance-requested-integration-event", 1)]
internal sealed class InvoiceIssuanceRequestedIntegrationEventHandler(
    ISender sender,
    ITransactionalEventPublisher<FinanceWriteModule> bus,
    IDateTimeProvider clock,
    IUnitOfWork unitOfWork)
    : IntegrationEventHandler<InvoiceIssuanceRequestedIntegrationEvent>
{
    public override async Task Handle(
        InvoiceIssuanceRequestedIntegrationEvent integrationEvent,
        CancellationToken cancellationToken = default)
    {
        Result<InvoiceOperationResponse> result = await sender.Send(
            BuildIssueCommand(integrationEvent),
            cancellationToken);

        if (result.IsSuccess)
        {
            if (result.Value.Replayed)
            {
                await PublishIssuedAsync(integrationEvent.OrderId, result.Value.InvoiceId, cancellationToken);
            }
            return;
        }

        if (result.Error.Type is ErrorType.Problem or ErrorType.Validation)
        {
            Result failed = await sender.Send(
                new RecordInvoiceIssuanceFailureCommand(
                    integrationEvent.OrderId,
                    result.Error.Description),
                cancellationToken);

            if (failed.IsFailure)
            {
                throw new OrderProException(nameof(RecordInvoiceIssuanceFailureCommand), failed.Error);
            }

            return;
        }

        // Concurrent IssueInvoice for the same order can lose the insert on unique(OrderId).
        // Replay the idempotent command so GetByOrderId / idempotency key returns the winner.
        if (result.Error.Type is ErrorType.Conflict)
        {
            Result<InvoiceOperationResponse> replay = await sender.Send(
                BuildIssueCommand(integrationEvent),
                cancellationToken);

            if (replay.IsSuccess)
            {
                if (replay.Value.Replayed)
                {
                    await PublishIssuedAsync(integrationEvent.OrderId, replay.Value.InvoiceId, cancellationToken);
                }

                return;
            }
        }

        throw new OrderProException(nameof(IssueInvoiceCommand), result.Error);
    }

    private async Task PublishIssuedAsync(Guid orderId, Guid invoiceId, CancellationToken cancellationToken)
    {
        await bus.PublishAsync(
            new InvoiceIssuedIntegrationEvent(
                Guid.NewGuid(),
                clock.UtcNow,
                orderId,
                invoiceId),
            cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);
    }

    private static IssueInvoiceCommand BuildIssueCommand(
        InvoiceIssuanceRequestedIntegrationEvent integrationEvent) =>
        new(
            integrationEvent.CustomerId,
            integrationEvent.OrderId,
            integrationEvent.Currency,
            [.. integrationEvent.Lines.Select(line => new IssueInvoiceLine(
                line.ProductId,
                line.Quantity,
                line.UnitPriceMinorUnits,
                line.OrderLineId,
                line.DiscountMinorUnits,
                line.TaxPercent,
                line.TaxMinorUnits,
                line.ProductNameSnapshot,
                line.ProductSkuSnapshot,
                line.UnitSnapshot,
                line.VendorNameSnapshot,
                line.UnitCostMinorUnits,
                line.PricingSource,
                line.PricingReference))],
            $"place-order-invoice:{integrationEvent.OrderId:D}",
            integrationEvent.CustomerNameSnapshot,
            integrationEvent.StoreNameSnapshot,
            integrationEvent.VendorNameSnapshot,
            integrationEvent.CustomerNationalCodeSnapshot,
            integrationEvent.CustomerEconomicCodeSnapshot,
            integrationEvent.CustomerAddressSnapshot,
            integrationEvent.CustomerPostalCodeSnapshot,
            integrationEvent.StoreAddressSnapshot,
            integrationEvent.DueDate);
}
