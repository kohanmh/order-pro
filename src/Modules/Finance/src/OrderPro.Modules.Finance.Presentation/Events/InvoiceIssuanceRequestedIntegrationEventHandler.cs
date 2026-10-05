using MediatR;
using OrderPro.BuildingBlocks.Application.EventBus;
using OrderPro.BuildingBlocks.Application.Exceptions;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Finance.Application.Invoices;
using OrderPro.Modules.Finance.Application.Invoices.Commands.IssueInvoice;
using OrderPro.Modules.Finance.Application.Invoices.Commands.RecordInvoiceIssuanceFailure;
using OrderPro.Modules.Finance.Domain.Invoices;
using OrderPro.Modules.Finance.IntegrationEvents;

namespace OrderPro.Modules.Finance.Presentation.Events;

internal sealed class InvoiceIssuanceRequestedIntegrationEventHandler(ISender sender)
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
                    line.UnitPriceMinorUnits))],
                $"place-order-invoice:{integrationEvent.OrderId:D}"),
            cancellationToken);

        if (result.IsSuccess || result.Error == InvoiceErrors.AlreadyExists)
        {
            return;
        }

        if (result.Error.Type is ErrorType.Problem)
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
