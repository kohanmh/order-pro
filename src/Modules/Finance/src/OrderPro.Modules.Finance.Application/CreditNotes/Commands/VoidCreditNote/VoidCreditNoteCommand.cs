using OrderPro.Modules.Finance.Domain.CreditNotes;
using OrderPro.Modules.Finance.Domain.FinanceMutationReceipts;
using OrderPro.Modules.Finance.Domain.Invoices;
using FluentValidation;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Finance.Application.Abstractions.Concurrency;
using OrderPro.Modules.Finance.Application.Abstractions.Data;
using OrderPro.Modules.Finance.Application.Abstractions.Idempotency;

namespace OrderPro.Modules.Finance.Application.CreditNotes.Commands.VoidCreditNote;

public sealed record VoidCreditNoteCommand(
    Guid CreditNoteId,
    Guid ActorId,
    string Reason,
    string RowVersion,
    string IdempotencyKey) : ICommand<CreditNoteResponse>;

internal sealed class VoidCreditNoteCommandValidator : AbstractValidator<VoidCreditNoteCommand>
{
    public VoidCreditNoteCommandValidator()
    {
        RuleFor(x => x.CreditNoteId).NotEmpty();
        RuleFor(x => x.ActorId).NotEmpty();
        RuleFor(x => x.Reason).NotEmpty().MaximumLength(2000);
        RuleFor(x => x.RowVersion).NotEmpty();
        RuleFor(x => x.IdempotencyKey).NotEmpty().MaximumLength(160);
    }
}

internal sealed class VoidCreditNoteCommandHandler(
    IInvoiceRepository invoices,
    ICreditNoteRepository creditNotes,
    IFinanceMutationReceiptRepository mutationReceipts,
    IDateTimeProvider clock,
    IUnitOfWork unitOfWork) : ICommandHandler<VoidCreditNoteCommand, CreditNoteResponse>
{
    public Task<Result<CreditNoteResponse>> Handle(
        VoidCreditNoteCommand request,
        CancellationToken cancellationToken) =>
        unitOfWork.ExecuteSerializableAsync(
            async ct =>
            {
                string key = request.IdempotencyKey.Trim();
                string fingerprint = FinanceFingerprint.ComputeLower(new
                {
                    id = request.CreditNoteId,
                    Reason = request.Reason.Trim(),
                    request.RowVersion
                });

                FinanceMutationReceipt? replay = await mutationReceipts.GetAsync("void_credit_note", key, ct);
                if (replay is not null)
                {
                    if (!string.Equals(replay.Fingerprint, fingerprint, StringComparison.Ordinal))
                    {
                        return Result.Failure<CreditNoteResponse>(CreditNoteErrors.IdempotencyConflict);
                    }

                    CreditNote? existing = await creditNotes.GetAsync(request.CreditNoteId, ct);
                    if (existing is null)
                    {
                        return Result.Failure<CreditNoteResponse>(CreditNoteErrors.NotFound);
                    }

                    Invoice? invoice = await invoices.GetAsync(existing.OriginalInvoiceId, ct);
                    return invoice is null
                        ? Result.Failure<CreditNoteResponse>(InvoiceErrors.NotFound(existing.OriginalInvoiceId))
                        : CreditNoteMappings.Map(existing, invoice.Currency, true);
                }

                CreditNote? note = await creditNotes.GetAsync(request.CreditNoteId, ct);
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
                Invoice? source = await invoices.GetAsync(note.OriginalInvoiceId, ct);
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
                mutationReceipts.Insert(FinanceMutationReceipt.Create(
                    "void_credit_note",
                    key,
                    fingerprint,
                    note.Id,
                    now));
                return CreditNoteMappings.Map(note, source.Currency, false);
            },
            CreditNoteErrors.ConcurrencyConflict,
            CreditNoteErrors.WriteConflict,
            cancellationToken);
}
