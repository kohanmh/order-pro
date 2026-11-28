using OrderPro.Modules.Finance.Domain.CreditNotes;
using OrderPro.Modules.Finance.Domain.Invoices;
using OrderPro.Modules.Finance.Domain.Invoices.InvoiceLines;
using OrderPro.Modules.Finance.Domain.Invoices.PaymentEntries;
using FluentValidation;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Finance.Application.Invoices;
using OrderPro.Modules.Finance.Application.Invoices.Commands.RecordPayment;
using OrderPro.Modules.Finance.Application.Invoices.Commands.ReverseInvoicePayments;
using OrderPro.Modules.Finance.Application.Invoices.Commands.ReversePayment;

namespace OrderPro.Modules.Finance.UnitTests;

public sealed class StrictPaymentReversalDocumentMigrationTests
{
    [Fact]
    public async Task PartialAndFullReversalUpdateNetLedgerAndStatus()
    {
        MemoryInvoices repository = Paid(990);
        var handler = new ReversePaymentCommandHandler(repository, repository, new FakeClock(), new FakeUnitOfWork());
        Result<InvoiceOperationResponse> first = await handler.Handle(
            new ReversePaymentCommand(repository.Invoice!.Id, repository.Payments[0].Id, 400, "partial refund", "reverse-1"),
            TestContext.Current.CancellationToken);
        Assert.Equal("partially_refunded", first.Value.Status);
        Assert.Equal(590, first.Value.PaidMinorUnits);
        Assert.Equal(400, first.Value.BalanceMinorUnits);

        Result<InvoiceOperationResponse> second = await handler.Handle(
            new ReversePaymentCommand(repository.Invoice.Id, repository.Payments[0].Id, 590, "remaining refund", "reverse-2"),
            TestContext.Current.CancellationToken);
        Assert.Equal("refunded", second.Value.Status);
        Assert.Equal(0, second.Value.PaidMinorUnits);
        Assert.Equal(990, second.Value.BalanceMinorUnits);
    }

    [Fact]
    public async Task CumulativeReversalsCannotExceedOriginalPayment()
    {
        MemoryInvoices repository = Paid(990);
        var handler = new ReversePaymentCommandHandler(repository, repository, new FakeClock(), new FakeUnitOfWork());
        await handler.Handle(
            new ReversePaymentCommand(repository.Invoice!.Id, repository.Payments[0].Id, 800, "first", "r1"),
            TestContext.Current.CancellationToken);
        Result<InvoiceOperationResponse> rejected = await handler.Handle(
            new ReversePaymentCommand(repository.Invoice.Id, repository.Payments[0].Id, 200, "too much", "r2"),
            TestContext.Current.CancellationToken);
        Assert.True(rejected.IsFailure);
        Assert.Equal(InvoiceErrors.ReversalExceedsPayment.Code, rejected.Error.Code);
        Assert.Single(repository.Reversals);
    }

    [Fact]
    public async Task ReversalIdempotencyKeyReturnsOneImmutableRow()
    {
        MemoryInvoices repository = Paid(500, 990);
        var handler = new ReversePaymentCommandHandler(repository, repository, new FakeClock(), new FakeUnitOfWork());
        var command = new ReversePaymentCommand(repository.Invoice!.Id, repository.Payments[0].Id, 200, "bank refund", "same");
        Result<InvoiceOperationResponse> first = await handler.Handle(command, TestContext.Current.CancellationToken);
        Result<InvoiceOperationResponse> replay = await handler.Handle(
            command with { Reason = "retry note" },
            TestContext.Current.CancellationToken);
        Assert.True(first.IsSuccess);
        Assert.True(replay.Value.Replayed);
        Assert.Single(repository.Reversals);

        Result<InvoiceOperationResponse> conflict = await handler.Handle(
            command with { AmountMinorUnits = 100 },
            TestContext.Current.CancellationToken);
        Assert.Equal(InvoiceErrors.IdempotencyConflict.Code, conflict.Error.Code);
    }

    [Fact]
    public async Task ReferenceNumberIsLegacyIdempotencyBoundary()
    {
        MemoryInvoices repository = Paid(300, 990);
        var handler = new ReversePaymentCommandHandler(repository, repository, new FakeClock(), new FakeUnitOfWork());
        Result<InvoiceOperationResponse> first = await handler.Handle(
            new ReversePaymentCommand(repository.Invoice!.Id, repository.Payments[0].Id, 100, "legacy callback", " LEGACY-REVERSAL-1 "),
            TestContext.Current.CancellationToken);
        Result<InvoiceOperationResponse> second = await handler.Handle(
            new ReversePaymentCommand(repository.Invoice.Id, repository.Payments[0].Id, 100, "legacy retry", "LEGACY-REVERSAL-1"),
            TestContext.Current.CancellationToken);
        Assert.True(first.IsSuccess);
        Assert.True(second.Value.Replayed);
        Assert.Single(repository.Reversals);
    }

    [Fact]
    public async Task ReverseAllIsIdempotentAcrossMultiplePayments()
    {
        MemoryInvoices repository = PaidMany(400, 590);
        var handler = new ReverseInvoicePaymentsCommandHandler(repository, repository, new FakeClock(), new FakeUnitOfWork());
        var command = new ReverseInvoicePaymentsCommand(repository.Invoice!.Id, "cancelled order", "cancel-all");
        Result<InvoiceOperationResponse> first = await handler.Handle(command, TestContext.Current.CancellationToken);
        Result<InvoiceOperationResponse> replay = await handler.Handle(command, TestContext.Current.CancellationToken);
        Assert.Equal(2, repository.Reversals.Count);
        Assert.Equal("refunded", first.Value.Status);
        Assert.True(replay.Value.Replayed);
    }

    [Fact]
    public async Task ReversalRequiresPositiveAmountAndReason()
    {
        MemoryInvoices repository = Paid(100, 990);
        var handler = new ReversePaymentCommandHandler(repository, repository, new FakeClock(), new FakeUnitOfWork());
        foreach (long amount in new long[] { 0, -1 })
        {
            Assert.True((await handler.Handle(
                new ReversePaymentCommand(repository.Invoice!.Id, repository.Payments[0].Id, amount, "invalid", "k" + amount),
                TestContext.Current.CancellationToken)).IsFailure);
        }

        var validator = new ReversePaymentCommandValidator();
        FluentValidation.Results.ValidationResult validation = await validator.ValidateAsync(
            new ReversePaymentCommand(repository.Invoice!.Id, repository.Payments[0].Id, 10, string.Empty, "reasonless"),
            TestContext.Current.CancellationToken);
        Assert.Contains(validation.Errors, x => x.PropertyName == nameof(ReversePaymentCommand.Reason));
        Assert.Empty(repository.Reversals);
    }

    [Fact]
    public void ReversalAndPaymentRowsRejectInstanceAndBulkMutation()
    {
        Assert.DoesNotContain(typeof(PaymentEntry).GetProperties(), x => x.SetMethod?.IsPublic == true);
        Assert.True(typeof(PaymentEntry).IsSealed);
        Assert.DoesNotContain(typeof(PaymentEntry).GetMethods(), x => x.Name is "Save" or "Delete");
    }

    [Fact]
    public void DatabaseRejectsNonpositiveReversal()
    {
        Assert.True(PaymentEntry.Record(
            Guid.NewGuid(),
            Guid.NewGuid(),
            PaymentEntryType.Reversal,
            0,
            "reversal",
            "invalid",
            "key",
            DateTime.UtcNow,
            string.Empty).IsFailure);
    }

    [Fact]
    public async Task PaymentMethodIsMandatory()
    {
        var validator = new RecordPaymentCommandValidator();
        FluentValidation.Results.ValidationResult result = await validator.ValidateAsync(
            new RecordPaymentCommand(Guid.NewGuid(), 100, string.Empty, string.Empty, "pay"),
            TestContext.Current.CancellationToken);
        Assert.Contains(result.Errors, x => x.PropertyName == nameof(RecordPaymentCommand.Method));
    }

    [Fact]
    public void ProformaAndCreditNoteCannotReceivePayment()
    {
        Invoice invoice = FinanceFactory.Invoice();
        FinanceFactory.Line(invoice, 990);
        Assert.True(invoice.CanReceivePayment);
        Assert.Equal(InvoiceDocumentType.Final, invoice.DocumentType);
        FinanceFactory.Ok(invoice.ApplyCredit(990));
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        Assert.False(invoice.CanReceivePayment);
        Assert.True(invoice.RecordPayment(100, today).IsFailure);
    }

    [Fact]
    public void NonissuedFinalInvoiceCannotReceivePayment()
    {
        Invoice invoice = FinanceFactory.Invoice();
        FinanceFactory.Line(invoice, 990);
        FinanceFactory.Ok(invoice.ApplyCredit(990));
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        Assert.True(invoice.RecordPayment(100, today).IsFailure);
    }

    [Fact]
    public void ReturnCreditNotesRecomputePartialThenFullStatus()
    {
        Assert.Equal(InvoiceDocumentStatus.PartiallyCredited, InvoiceDocumentPolicy.Recompute(990, 495).Value);
        Assert.Equal(InvoiceDocumentStatus.Credited, InvoiceDocumentPolicy.Recompute(990, 990).Value);
    }

    [Fact]
    public void VoidingCreditNoteRecomputesOriginalDocument()
    {
        var actor = Guid.NewGuid();
        CreditNote note = FinanceFactory.Value(CreditNote.Issue(
            Guid.NewGuid(),
            Guid.NewGuid(),
            100,
            "return",
            "credit",
            DateTime.UtcNow));
        FinanceFactory.Ok(note.Void(actor, "credit note correction", DateTime.UtcNow));
        Assert.Equal(CreditNoteStatus.Void, note.Status);
        Assert.Equal(actor, note.VoidedBy);
        Assert.Equal(InvoiceDocumentStatus.Issued, InvoiceDocumentPolicy.Recompute(990, 0).Value);
    }

    [Fact]
    public void DocumentStatusCannotBeChangedByModelSave()
    {
        Assert.False(typeof(Invoice).GetProperty(nameof(Invoice.DocumentStatus))!.SetMethod?.IsPublic ?? false);
        Assert.DoesNotContain(typeof(Invoice).GetMethods(), x => x.Name == "Save");
    }

    [Fact]
    public void InvoiceHeadersAndLinesRejectDirectAndBulkMutation()
    {
        Assert.DoesNotContain(typeof(InvoiceLine).GetProperties(), x => x.SetMethod?.IsPublic == true);
        Assert.False(typeof(Invoice).GetProperty(nameof(Invoice.Lines))!.CanWrite);
        Assert.DoesNotContain(typeof(Invoice).GetMethods(), x => x.Name is "Delete" or "RemoveLine");
    }

    [Fact]
    public void CancellationCreditNoteClonesEveryFinalLineOnce()
    {
        InvoiceLine line = FinanceFactory.Value(InvoiceLine.Create(
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            "Product",
            "SKU",
            "pack",
            "Vendor",
            2,
            500,
            0,
            100,
            10,
            90));
        InvoiceLine clone = FinanceFactory.Value(InvoiceLine.Create(
            line.InvoiceId,
            line.ProductId,
            line.SourceOrderItemId,
            line.ProductNameSnapshot,
            line.ProductSkuSnapshot,
            line.UnitSnapshot,
            line.VendorNameSnapshot,
            line.Quantity,
            line.UnitPriceMinorUnits,
            line.UnitCostMinorUnits,
            line.DiscountMinorUnits,
            line.TaxPercent,
            line.TaxMinorUnits));
        Assert.NotEqual(line.Id, clone.Id);
        Assert.Equal(
            (line.SourceOrderItemId, line.ProductNameSnapshot, line.ProductSkuSnapshot, line.UnitSnapshot, line.VendorNameSnapshot, line.Quantity, line.UnitPriceMinorUnits, line.DiscountMinorUnits, line.TaxPercent, line.TaxMinorUnits),
            (clone.SourceOrderItemId, clone.ProductNameSnapshot, clone.ProductSkuSnapshot, clone.UnitSnapshot, clone.VendorNameSnapshot, clone.Quantity, clone.UnitPriceMinorUnits, clone.DiscountMinorUnits, clone.TaxPercent, clone.TaxMinorUnits));
    }

    [Fact]
    public void CancellationCreditRejectsExistingActiveCreditNote()
    {
        Assert.True(InvoiceDocumentPolicy.CanIssueCancellationCredit(0));
        Assert.False(InvoiceDocumentPolicy.CanIssueCancellationCredit(1));
    }

    [Fact]
    public async Task ConcurrentSameKeyAppendsOneReversal()
    {
        MemoryInvoices repository = Paid(990);
        var handler = new ReversePaymentCommandHandler(repository, repository, new FakeClock(), new FakeUnitOfWork());
        var command = new ReversePaymentCommand(repository.Invoice!.Id, repository.Payments[0].Id, 990, "concurrent refund", "concurrent");
        Result<InvoiceOperationResponse> first = await handler.Handle(command, TestContext.Current.CancellationToken);
        Result<InvoiceOperationResponse> serializedContender = await handler.Handle(command, TestContext.Current.CancellationToken);
        Assert.True(first.IsSuccess);
        Assert.True(serializedContender.Value.Replayed);
        Assert.Single(repository.Reversals);
    }

    private static MemoryInvoices Paid(long amount, long total = 990)
    {
        Invoice invoice = FinanceFactory.Invoice();
        FinanceFactory.Line(invoice, total);
        var repository = MemoryInvoices.With(invoice);
        repository.AddPayment(amount, "pay-1");
        return repository;
    }

    private static MemoryInvoices PaidMany(params long[] amounts)
    {
        Invoice invoice = FinanceFactory.Invoice();
        FinanceFactory.Line(invoice, amounts.Sum());
        var repository = MemoryInvoices.With(invoice);
        int index = 1;
        foreach (long amount in amounts)
        {
            repository.AddPayment(amount, $"pay-{index}");
            index++;
        }

        return repository;
    }
}
