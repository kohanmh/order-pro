using OrderPro.Modules.Finance.Domain.CreditNotes;
using OrderPro.Modules.Finance.Domain.CreditNotes.CreditNoteLines;
using OrderPro.BuildingBlocks.Application.Idempotency;
using OrderPro.Modules.Finance.Domain.Invoices;
using OrderPro.Modules.Finance.Domain.Invoices.InvoiceLines;
using OrderPro.Modules.Customers.PublicApi;
using OrderPro.Modules.Finance.Application.Abstractions.Data;
using OrderPro.Modules.Finance.Application.Abstractions.Idempotency;

namespace OrderPro.Modules.Finance.Application.CreditNotes.Commands.IssueCreditNote;

internal sealed class IssueCreditNoteCommandHandler(
    IInvoiceCommandRepository invoices,
    ICreditNoteCommandRepository creditNotes,
    IBusinessIdempotency<FinanceWriteModule> operations,
    ICustomerStoreAccessApi customers,
    IDateTimeProvider clock,
    IUnitOfWork unitOfWork) : ICommandHandler<IssueCreditNoteCommand, CreditNoteResponse>
{
    public Task<Result<CreditNoteResponse>> Handle(
        IssueCreditNoteCommand request,
        CancellationToken cancellationToken) =>
        unitOfWork.ExecuteSerializableAsync(
            async transactionToken =>
            {
                if (request.Lines.Count is 0 or > 500)
                {
                    return Result.Failure<CreditNoteResponse>(CreditNoteErrors.InvalidLineCount);
                }

                IssueCreditNoteLine[] requested = request.Lines
                    .GroupBy(x => x.ProductId)
                    .Select(g => new IssueCreditNoteLine(g.Key, g.Sum(x => x.Quantity)))
                    .OrderBy(x => x.ProductId)
                    .ToArray();
                return await FinanceResourceReplay.ResolveAsync(operations, FinanceOperations.IssueCreditNote(request, requested),
                async (scope, ct) =>
                {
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
                        && (request.ActorId == Guid.Empty
                            || !await customers.CanAccessFinancialScopeAsync(request.ActorId, source.CustomerId, ct)))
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
                        IdempotencyKey.Create(request.IdempotencyKey).Value,
                        now);
                    if (issued.IsFailure)
                    {
                        return Result.Failure<CreditNoteResponse>(issued.Error);
                    }

                    CreditNote note = issued.Value;
                    creditNotes.Add(note);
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
                    scope.SetCompletionTime(now);
                    return CreditNoteMappings.Map(note, source.Currency, false);
                }, response => response.Id, async (resourceId, ct) =>
                {
                    CreditNote? existing = await creditNotes.GetByIdAsync(resourceId, ct);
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
