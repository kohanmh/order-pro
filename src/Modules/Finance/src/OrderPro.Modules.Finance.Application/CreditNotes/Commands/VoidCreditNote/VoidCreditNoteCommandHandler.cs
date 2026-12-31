using OrderPro.Modules.Finance.Domain.CreditNotes;
using OrderPro.BuildingBlocks.Application.Idempotency;
using OrderPro.Modules.Finance.Domain.Invoices;
using OrderPro.Modules.Finance.Application.Abstractions.Concurrency;
using OrderPro.Modules.Finance.Application.Abstractions.Data;
using OrderPro.Modules.Finance.Application.Abstractions.Idempotency;

namespace OrderPro.Modules.Finance.Application.CreditNotes.Commands.VoidCreditNote;

internal sealed class VoidCreditNoteCommandHandler(
    IInvoiceCommandRepository invoices,
    ICreditNoteCommandRepository creditNotes,
    IBusinessIdempotency<FinanceWriteModule> operations,
    IDateTimeProvider clock,
    IUnitOfWork unitOfWork) : ICommandHandler<VoidCreditNoteCommand, CreditNoteResponse>
{
    public Task<Result<CreditNoteResponse>> Handle(
        VoidCreditNoteCommand request,
        CancellationToken cancellationToken) =>
        unitOfWork.ExecuteSerializableAsync(
            async transactionToken =>
            {
                return await FinanceResourceReplay.ResolveAsync(operations, FinanceOperations.VoidCreditNote(request),
                async (scope, ct) =>
                {
                    CreditNote? note = await creditNotes.GetByIdAsync(request.CreditNoteId, ct);
                    if (note is null)
                    {
                        return Result.Failure<CreditNoteResponse>(CreditNoteErrors.NotFound);
                    }

                    Result<byte[]> rowVersion = RowVersionParser.Parse(request.RowVersion);
                    if (rowVersion.IsFailure)
                    {
                        return Result.Failure<CreditNoteResponse>(rowVersion.Error);
                    }

                    creditNotes.SetOriginalRowVersion(note, rowVersion.Value);
                    Invoice? source = await invoices.GetByIdAsync(note.OriginalInvoiceId, ct);
                    if (source is null)
                    {
                        return Result.Failure<CreditNoteResponse>(InvoiceErrors.NotFound(note.OriginalInvoiceId));
                    }

                    DateTime now = clock.UtcNow;
                    Result voided = note.Void(request.ActorId, request.Reason, now);
                    if (voided.IsFailure)
                    {
                        return Result.Failure<CreditNoteResponse>(voided.Error);
                    }

                    Result creditReversed = source.ApplyCredit(-note.TotalMinorUnits);
                    if (creditReversed.IsFailure)
                    {
                        return Result.Failure<CreditNoteResponse>(creditReversed.Error);
                    }
                    scope.SetCompletionTime(now);
                    return CreditNoteMappings.Map(note, source.Currency, false);
                }, response => response.Id, async (resourceId, ct) =>
                {
                    CreditNote? existing = await creditNotes.GetByIdAsync(request.CreditNoteId, ct);
                    if (existing is null)
                    {
                        return Result.Failure<CreditNoteResponse>(CreditNoteErrors.NotFound);
                    }

                    Invoice? invoice = await invoices.GetByIdAsync(existing.OriginalInvoiceId, ct);
                    return invoice is null
                        ? Result.Failure<CreditNoteResponse>(InvoiceErrors.NotFound(existing.OriginalInvoiceId))
                        : CreditNoteMappings.Map(existing, invoice.Currency, true);
                }, transactionToken);
            },
            CreditNoteErrors.ConcurrencyConflict,
            CreditNoteErrors.WriteConflict,
            cancellationToken);
}
