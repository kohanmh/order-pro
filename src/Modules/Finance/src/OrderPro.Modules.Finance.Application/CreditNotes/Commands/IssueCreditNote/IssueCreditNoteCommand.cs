using OrderPro.Modules.Finance.Domain.CreditNotes;
using OrderPro.Modules.Finance.Domain.CreditNotes.CreditNoteLines;
using OrderPro.Modules.Finance.Domain.FinanceMutationReceipts;
using OrderPro.Modules.Finance.Domain.Invoices;
using OrderPro.Modules.Finance.Domain.Invoices.InvoiceLines;
using FluentValidation;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Finance.Application.Abstractions.Customers;
using OrderPro.Modules.Finance.Application.Abstractions.Data;
using OrderPro.Modules.Finance.Application.Abstractions.Idempotency;

namespace OrderPro.Modules.Finance.Application.CreditNotes.Commands.IssueCreditNote;

/// <summary>Caller supplies product + quantity only; money fields are computed from the original invoice line.</summary>
public sealed record IssueCreditNoteLine(Guid ProductId, int Quantity);

public sealed record IssueCreditNoteCommand(
    Guid InvoiceId,
    Guid ReturnRequestId,
    string Reason,
    IReadOnlyList<IssueCreditNoteLine> Lines,
    string IdempotencyKey,
    string AccessToken = "",
    bool CanReadFinance = true) : ICommand<CreditNoteResponse>;

internal sealed class IssueCreditNoteCommandValidator : AbstractValidator<IssueCreditNoteCommand>
{
    public IssueCreditNoteCommandValidator()
    {
        RuleFor(x => x.InvoiceId).NotEmpty();
        RuleFor(x => x.ReturnRequestId).NotEmpty();
        RuleFor(x => x.Reason).NotEmpty().MaximumLength(2000);
        RuleFor(x => x.Lines).NotEmpty();
        RuleFor(x => x.IdempotencyKey).NotEmpty().MaximumLength(160);
        RuleForEach(x => x.Lines).ChildRules(line =>
        {
            line.RuleFor(x => x.ProductId).NotEmpty();
            line.RuleFor(x => x.Quantity).GreaterThan(0);
        });
    }
}

internal sealed class IssueCreditNoteCommandHandler(
    IInvoiceRepository invoices,
    ICreditNoteRepository creditNotes,
    IFinanceMutationReceiptRepository mutationReceipts,
    ICustomerFinancialAccessClient access,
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
                IssueCreditNoteLine[] requested = request.Lines
                    .GroupBy(x => x.ProductId)
                    .Select(g => new IssueCreditNoteLine(g.Key, g.Sum(x => x.Quantity)))
                    .OrderBy(x => x.ProductId)
                    .ToArray();
                string fingerprint = FinanceFingerprint.ComputeLower(new
                {
                    invoiceId = request.InvoiceId,
                    request.ReturnRequestId,
                    Reason = request.Reason.Trim(),
                    Lines = requested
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

                if (source.DocumentStatus == InvoiceDocumentStatus.Void)
                {
                    return Result.Failure<CreditNoteResponse>(InvoiceErrors.AlreadyVoid);
                }

                if (!request.CanReadFinance
                    && (string.IsNullOrWhiteSpace(request.AccessToken)
                        || !await access.CanAccessAsync(source.CustomerId, request.AccessToken, ct)))
                {
                    return Result.Failure<CreditNoteResponse>(InvoiceErrors.NotFound(request.InvoiceId));
                }

                IReadOnlyList<CreditNoteLine> alreadyCredited =
                    await creditNotes.GetIssuedLinesForInvoiceAsync(request.InvoiceId, ct);

                var computed = new List<(Guid ProductId, int Quantity, long UnitPrice, long Discount, decimal TaxPercent, long Tax)>();
                foreach (IssueCreditNoteLine line in requested)
                {
                    InvoiceLine[] originals = source.Lines.Where(x => x.ProductId == line.ProductId).ToArray();
                    if (originals.Length != 1)
                    {
                        return Result.Failure<CreditNoteResponse>(CreditNoteErrors.LineExceedsOriginal);
                    }

                    InvoiceLine original = originals[0];
                    int creditedQuantity = alreadyCredited
                        .Where(x => x.ProductId == line.ProductId)
                        .Sum(x => x.Quantity);
                    long creditedDiscount = alreadyCredited
                        .Where(x => x.ProductId == line.ProductId)
                        .Sum(x => x.DiscountMinorUnits);
                    long creditedTax = alreadyCredited
                        .Where(x => x.ProductId == line.ProductId)
                        .Sum(x => x.TaxMinorUnits);
                    if (!InvoiceIssuancePolicy.CumulativeQuantityFits(original.Quantity, creditedQuantity, line.Quantity))
                    {
                        return Result.Failure<CreditNoteResponse>(CreditNoteErrors.LineExceedsOriginal);
                    }

                    int remainingQuantity = original.Quantity - creditedQuantity;
                    (long discount, long tax) = InvoiceIssuancePolicy.AllocateCreditAmounts(
                        line.Quantity,
                        original.Quantity,
                        remainingQuantity,
                        Math.Max(0, original.DiscountMinorUnits - creditedDiscount),
                        Math.Max(0, original.TaxMinorUnits - creditedTax),
                        original.DiscountMinorUnits,
                        original.TaxMinorUnits);
                    computed.Add((
                        original.ProductId,
                        line.Quantity,
                        original.UnitPriceMinorUnits,
                        discount,
                        original.TaxPercent,
                        tax));
                }

                long total = computed.Sum(x =>
                    InvoiceIssuancePolicy.CreditLineNet(x.Quantity, x.UnitPrice, x.Discount, x.Tax));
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
                foreach ((Guid ProductId, int Quantity, long UnitPrice, long Discount, decimal TaxPercent, long Tax) line in computed)
                {
                    Result<CreditNoteLine> created = CreditNoteLine.Create(
                        note.Id,
                        line.ProductId,
                        line.Quantity,
                        line.UnitPrice,
                        line.Discount,
                        line.TaxPercent,
                        line.Tax);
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
