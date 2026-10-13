using MediatR;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.EventBus;
using OrderPro.BuildingBlocks.Application.Exceptions;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Finance.Application.Invoices;
using OrderPro.Modules.Finance.Application.Invoices.Commands.IssueInvoice;
using OrderPro.Modules.Finance.Application.Invoices.Commands.RecordInvoiceIssuanceFailure;
using OrderPro.Modules.Finance.Domain.Invoices;
using OrderPro.Modules.Finance.IntegrationEvents;

namespace OrderPro.Modules.Finance.Presentation.Events;

internal sealed class InvoiceIssuanceRequestedIntegrationEventHandler(
    ISender sender,
    IEventBus bus,
    IDateTimeProvider clock)
    : IntegrationEventHandler<InvoiceIssuanceRequestedIntegrationEvent>
{
    public override async Task Handle(
        InvoiceIssuanceRequestedIntegrationEvent integrationEvent,
        CancellationToken cancellationToken = default)
    {
        Result<InvoiceOperationResponse> result = await sender.Send(
            new IssueInvoiceCommand(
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
                integrationEvent.DueDate),
            cancellationToken);

        if (result.IsSuccess)
        {
            await bus.PublishAsync(
                new InvoiceIssuedIntegrationEvent(
                    Guid.NewGuid(),
                    clock.UtcNow,
                    integrationEvent.OrderId,
                    result.Value.InvoiceId),
                cancellationToken);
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

        throw new OrderProException(nameof(IssueInvoiceCommand), result.Error);
    }
}
