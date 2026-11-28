using OrderPro.Modules.Finance.Domain.FinanceMutationReceipts;
using OrderPro.Modules.Finance.Domain.Invoices;
using FluentValidation;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Finance.Application.Abstractions.Concurrency;
using OrderPro.Modules.Finance.Application.Abstractions.Data;
using OrderPro.Modules.Finance.Application.Abstractions.Idempotency;

namespace OrderPro.Modules.Finance.Application.Invoices.Commands.VoidInvoice;

public sealed record VoidInvoiceCommand(
    Guid InvoiceId,
    Guid ActorId,
    string Reason,
    string RowVersion,
    string IdempotencyKey) : ICommand<InvoiceResponse>;

internal sealed class VoidInvoiceCommandValidator : AbstractValidator<VoidInvoiceCommand>
{
    public VoidInvoiceCommandValidator()
    {
        RuleFor(x => x.InvoiceId).NotEmpty();
        RuleFor(x => x.ActorId).NotEmpty();
        RuleFor(x => x.Reason).NotEmpty().MaximumLength(2000);
        RuleFor(x => x.RowVersion).NotEmpty();
        RuleFor(x => x.IdempotencyKey).NotEmpty().MaximumLength(160);
    }
}

internal sealed class VoidInvoiceCommandHandler(
    IInvoiceRepository invoices,
    IFinanceMutationReceiptRepository mutationReceipts,
    IDateTimeProvider clock,
    IUnitOfWork unitOfWork) : ICommandHandler<VoidInvoiceCommand, InvoiceResponse>
{
    public Task<Result<InvoiceResponse>> Handle(
        VoidInvoiceCommand request,
        CancellationToken cancellationToken) =>
        unitOfWork.ExecuteSerializableAsync(
            async ct =>
            {
                string key = request.IdempotencyKey.Trim();
                string fingerprint = FinanceFingerprint.ComputeLower(new
                {
                    id = request.InvoiceId,
                    Reason = request.Reason.Trim(),
                    request.RowVersion
                });

                FinanceMutationReceipt? replay = await mutationReceipts.GetAsync("void_invoice", key, ct);
                if (replay is not null)
                {
                    if (!string.Equals(replay.Fingerprint, fingerprint, StringComparison.Ordinal))
                    {
                        return Result.Failure<InvoiceResponse>(InvoiceErrors.IdempotencyConflict);
                    }

                    Invoice? existing = await invoices.GetWithLinesAsync(request.InvoiceId, ct);
                    return existing is null
                        ? Result.Failure<InvoiceResponse>(InvoiceErrors.NotFound(request.InvoiceId))
                        : InvoiceMappings.Invoice(existing);
                }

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

                mutationReceipts.Insert(FinanceMutationReceipt.Create(
                    "void_invoice",
                    key,
                    fingerprint,
                    invoice.Id,
                    now));
                return InvoiceMappings.Invoice(invoice);
            },
            InvoiceErrors.WriteConflict,
            InvoiceErrors.IdempotencyConflict,
            cancellationToken);
}
