using OrderPro.BuildingBlocks.Application.Idempotency;
using OrderPro.Modules.Finance.Domain.Invoices;
using OrderPro.Modules.Finance.Application.Abstractions.Concurrency;
using OrderPro.Modules.Finance.Application.Abstractions.Data;
using OrderPro.Modules.Finance.Application.Abstractions.Idempotency;

namespace OrderPro.Modules.Finance.Application.Invoices.Commands.VoidInvoice;

internal sealed class VoidInvoiceCommandHandler(
    IInvoiceCommandRepository invoices,
    IBusinessIdempotency<FinanceWriteModule> operations,
    IDateTimeProvider clock,
    IUnitOfWork unitOfWork) : ICommandHandler<VoidInvoiceCommand, InvoiceResponse>
{
    public Task<Result<InvoiceResponse>> Handle(
        VoidInvoiceCommand request,
        CancellationToken cancellationToken) =>
        unitOfWork.ExecuteSerializableAsync(
            async transactionToken =>
            {
                return await FinanceResourceReplay.ResolveAsync(operations, FinanceOperations.VoidInvoice(request),
                async (scope, ct) =>
                {
                    Invoice? invoice = await invoices.GetWithLinesAsync(request.InvoiceId, ct);
                    if (invoice is null)
                    {
                        return Result.Failure<InvoiceResponse>(InvoiceErrors.NotFound(request.InvoiceId));
                    }

                    Result<byte[]> rowVersion = RowVersionParser.Parse(request.RowVersion);
                    if (rowVersion.IsFailure)
                    {
                        return Result.Failure<InvoiceResponse>(rowVersion.Error);
                    }

                    invoices.SetOriginalRowVersion(invoice, rowVersion.Value);
                    DateTime now = clock.UtcNow;
                    Result voided = invoice.Void(request.ActorId, request.Reason, now);
                    if (voided.IsFailure)
                    {
                        return Result.Failure<InvoiceResponse>(voided.Error);
                    }
                    scope.SetCompletionTime(now);
                    return InvoiceMappings.Invoice(invoice);
                }, response => response.Id, async (resourceId, ct) =>
                {
                    Invoice? existing = await invoices.GetWithLinesAsync(request.InvoiceId, ct);
                    return existing is null
                        ? Result.Failure<InvoiceResponse>(InvoiceErrors.NotFound(request.InvoiceId))
                        : InvoiceMappings.Invoice(existing);
                }, transactionToken);
            },
            InvoiceErrors.WriteConflict,
            InvoiceErrors.IdempotencyConflict,
            cancellationToken);
}
