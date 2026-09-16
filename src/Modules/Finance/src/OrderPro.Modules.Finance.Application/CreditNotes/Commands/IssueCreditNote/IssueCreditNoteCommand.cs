using FluentValidation;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Finance.Application.Abstractions.Data;
using OrderPro.Modules.Finance.Application.Abstractions.Idempotency;
using OrderPro.Modules.Finance.Domain.CreditNotes;
using OrderPro.Modules.Finance.Domain.Invoices;
using OrderPro.Modules.Finance.Domain.Mutations;

namespace OrderPro.Modules.Finance.Application.CreditNotes.Commands.IssueCreditNote;

public sealed record IssueCreditNoteLine(
    Guid ProductId,
    int Quantity,
    long UnitPriceMinorUnits,
    long DiscountMinorUnits,
    decimal TaxPercent,
    long TaxMinorUnits);

public sealed record IssueCreditNoteCommand(
    Guid InvoiceId,
    Guid? ReturnRequestId,
    string Reason,
    IReadOnlyList<IssueCreditNoteLine> Lines,
    string IdempotencyKey) : ICommand<CreditNoteResponse>;

internal sealed class IssueCreditNoteCommandValidator : AbstractValidator<IssueCreditNoteCommand>
{
    public IssueCreditNoteCommandValidator()
    {
        RuleFor(x => x.InvoiceId).NotEmpty();
        RuleFor(x => x.Reason).NotEmpty().MaximumLength(2000);
        RuleFor(x => x.Lines).NotEmpty();
        RuleFor(x => x.IdempotencyKey).NotEmpty().MaximumLength(160);
    }
}

internal sealed class IssueCreditNoteCommandHandler(
    IInvoiceRepository invoices,
    ICreditNoteRepository creditNotes,
    IFinanceMutationReceiptRepository mutationReceipts,
    IDateTimeProvider clock,
    IUnitOfWork unitOfWork) : ICommandHandler<IssueCreditNoteCommand, CreditNoteResponse>
{
    public Task<Result<CreditNoteResponse>> Handle(
        IssueCreditNoteCommand request,
        CancellationToken cancellationToken) =>
        unitOfWork.ExecuteSerializableAsync(
            async ct =>
            {
                if (request.Lines.Count is 0 or > 500)
                {
                    return Result.Failure<CreditNoteResponse>(CreditNoteErrors.InvalidLineCount);
                }

                string key = request.IdempotencyKey.Trim();
                IssueCreditNoteLine[] canonical = request.Lines
                    .OrderBy(x => x.ProductId)
                    .ThenBy(x => x.Quantity)
                    .ThenBy(x => x.UnitPriceMinorUnits)
                    .ToArray();
                string fingerprint = FinanceFingerprint.ComputeLower(new
                {
                    invoiceId = request.InvoiceId,
                    request.ReturnRequestId,
                    Reason = request.Reason.Trim(),
                    Lines = canonical
                });

                FinanceMutationReceipt? replay = await mutationReceipts.GetAsync("issue_credit_note", key, ct);
                if (replay is not null)
                {
                    if (!string.Equals(replay.Fingerprint, fingerprint, StringComparison.Ordinal))
                    {
                        return Result.Failure<CreditNoteResponse>(CreditNoteErrors.IdempotencyConflict);
                    }

                    CreditNote? existing = await creditNotes.GetAsync(replay.ResourceId, ct);
                    if (existing is null)
                    {
                        return Result.Failure<CreditNoteResponse>(CreditNoteErrors.NotFound);
                    }

                    Invoice? invoice = await invoices.GetAsync(existing.OriginalInvoiceId, ct);
                    return invoice is null
                        ? Result.Failure<CreditNoteResponse>(InvoiceErrors.NotFound(existing.OriginalInvoiceId))
                        : CreditNoteMappings.Map(existing, invoice.Currency, true);
                }

                Invoice? source = await invoices.GetWithLinesAsync(request.InvoiceId, ct);
                if (source is null)
                {
                    return Result.Failure<CreditNoteResponse>(InvoiceErrors.NotFound(request.InvoiceId));
                }

                IReadOnlyList<CreditNoteLine> alreadyCredited =
                    await creditNotes.GetIssuedLinesForInvoiceAsync(request.InvoiceId, ct);
                foreach (IGrouping<(Guid ProductId, long UnitPriceMinorUnits), IssueCreditNoteLine> group in canonical
                             .GroupBy(x => (x.ProductId, x.UnitPriceMinorUnits)))
                {
                    int originalQuantity = source.Lines
                        .Where(x => x.ProductId == group.Key.ProductId && x.UnitPriceMinorUnits == group.Key.UnitPriceMinorUnits)
                        .Sum(x => x.Quantity);
                    int creditedQuantity = alreadyCredited
                        .Where(x => x.ProductId == group.Key.ProductId && x.UnitPriceMinorUnits == group.Key.UnitPriceMinorUnits)
                        .Sum(x => x.Quantity);
                    if (group.Sum(x => x.Quantity) > originalQuantity - creditedQuantity)
                    {
                        return Result.Failure<CreditNoteResponse>(CreditNoteErrors.LineExceedsOriginal);
                    }
                }

                long total = canonical.Sum(x =>
                    InvoiceIssuancePolicy.CreditLineNet(
                        x.Quantity,
                        x.UnitPriceMinorUnits,
                        x.DiscountMinorUnits,
                        x.TaxMinorUnits));
                if (total <= 0 || total > source.TotalMinorUnits - source.CreditedMinorUnits)
                {
                    return Result.Failure<CreditNoteResponse>(CreditNoteErrors.ExceedsInvoiceBalance);
                }

                DateTime now = clock.UtcNow;
                Result<CreditNote> issued = CreditNote.Issue(
                    request.InvoiceId,
                    request.ReturnRequestId,
                    total,
                    request.Reason,
                    key,
                    now);
                if (issued.IsFailure)
                {
                    return Result.Failure<CreditNoteResponse>(issued.Error);
                }

                CreditNote note = issued.Value;
                creditNotes.Insert(note);
                foreach (IssueCreditNoteLine line in canonical)
                {
                    Result<CreditNoteLine> created = CreditNoteLine.Create(
                        note.Id,
                        line.ProductId,
                        line.Quantity,
                        line.UnitPriceMinorUnits,
                        line.DiscountMinorUnits,
                        line.TaxPercent,
                        line.TaxMinorUnits);
                    if (created.IsFailure)
                    {
                        return Result.Failure<CreditNoteResponse>(created.Error);
                    }

                    creditNotes.InsertLine(created.Value);
                }

                Result creditApplied = source.ApplyCredit(total);
                if (creditApplied.IsFailure)
                {
                    return Result.Failure<CreditNoteResponse>(creditApplied.Error);
                }

                mutationReceipts.Insert(FinanceMutationReceipt.Create(
                    "issue_credit_note",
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
