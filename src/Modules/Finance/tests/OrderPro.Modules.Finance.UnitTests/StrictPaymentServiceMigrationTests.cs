using OrderPro.Modules.Finance.Domain.Invoices;
using OrderPro.Modules.Finance.Domain.Invoices.PaymentEntries;
using FluentValidation;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Finance.Application.Invoices;
using OrderPro.Modules.Finance.Application.Invoices.Commands.RecordPayment;

namespace OrderPro.Modules.Finance.UnitTests;

public sealed class StrictPaymentServiceMigrationTests
{
    [Fact]
    public async Task PartialPaymentSetsStatusPartial()
    {
        MemoryInvoices repository = PaidReady();
        Result<InvoiceOperationResponse> result = await Pay(repository, 400, "partial");
        Assert.Equal("partial", result.Value.Status);
        Assert.Equal(600, result.Value.BalanceMinorUnits);
        Assert.Equal(400, repository.Payments.Single().AmountMinorUnits);
    }

    [Fact]
    public async Task FullPaymentSetsStatusPaid()
    {
        MemoryInvoices repository = PaidReady();
        await Pay(repository, 400, "first");
        Result<InvoiceOperationResponse> result = await Pay(repository, 600, "second");
        Assert.Equal("paid", result.Value.Status);
        Assert.Equal(0, result.Value.BalanceMinorUnits);
    }

    [Fact]
    public async Task SameIdempotencyKeyReturnsOnePayment()
    {
        MemoryInvoices repository = PaidReady();
        Result<InvoiceOperationResponse> first = await Pay(repository, 400, "same", " BANK-100 ");
        Result<InvoiceOperationResponse> second = await Pay(repository, 400, "same", "BANK-100");
        Assert.True(first.IsSuccess);
        Assert.True(second.Value.Replayed);
        Assert.Single(repository.Payments);
    }

    [Fact]
    public async Task SameReferenceIsIdempotentForLegacyCaller()
    {
        MemoryInvoices repository = PaidReady();
        Result<InvoiceOperationResponse> first = await Pay(repository, 400, string.Empty, " LEGACY-BANK-REF ");
        Result<InvoiceOperationResponse> second = await Pay(repository, 400, string.Empty, "LEGACY-BANK-REF");
        Assert.True(first.IsSuccess);
        Assert.True(second.Value.Replayed);
        Assert.Single(repository.Payments);
    }

    [Fact]
    public async Task ReusedPaymentKeyWithDifferentAmountIsRejected()
    {
        MemoryInvoices repository = PaidReady();
        await Pay(repository, 400, "same");
        Result<InvoiceOperationResponse> conflict = await Pay(repository, 500, "same");
        Assert.True(conflict.IsFailure);
        Assert.Equal(InvoiceErrors.IdempotencyConflict.Code, conflict.Error.Code);
    }

    [Fact]
    public async Task OverpaymentIsRejectedWithoutCreatingPayment()
    {
        MemoryInvoices repository = PaidReady();
        await Pay(repository, 900, "first");
        Result<InvoiceOperationResponse> rejected = await Pay(repository, 200, "second");
        Assert.True(rejected.IsFailure);
        Assert.Single(repository.Payments);
        Assert.Equal(900, repository.Invoice!.PaidMinorUnits);
    }

    [Fact]
    public async Task NonpositiveAmountIsRejected()
    {
        MemoryInvoices repository = PaidReady();
        foreach (long amount in new long[] { 0, -10 })
        {
            Assert.True((await Pay(repository, amount, "bad" + amount)).IsFailure);
        }

        Assert.Empty(repository.Payments);
    }

    [Fact]
    public void RecomputeMarksOverdueAfterDueDate()
    {
        var today = new DateOnly(2026, 8, 23);
        Result<InvoiceStatus> status = InvoicePaymentStatusPolicy.Compute(1_000, 0, 0, today.AddDays(-1), today);
        Assert.Equal(InvoiceStatus.Overdue, status.Value);
    }

    [Fact]
    public void RecomputeIsIdempotent()
    {
        var today = new DateOnly(2026, 8, 23);
        Result<InvoiceStatus> first = InvoicePaymentStatusPolicy.Compute(1_000, 1_000, 0, null, today);
        Result<InvoiceStatus> second = InvoicePaymentStatusPolicy.Compute(1_000, 1_000, 0, null, today);
        Assert.Equal(InvoiceStatus.Paid, first.Value);
        Assert.Equal(first.Value, second.Value);
    }

    [Fact]
    public void ComputePaymentStatusPureFunction()
    {
        var today = new DateOnly(2026, 8, 23);
        Assert.Equal(InvoiceStatus.Unpaid, InvoicePaymentStatusPolicy.Compute(1_000, 0, 0, null, today).Value);
        Assert.Equal(InvoiceStatus.PartiallyPaid, InvoicePaymentStatusPolicy.Compute(1_000, 500, 0, null, today).Value);
        Assert.Equal(InvoiceStatus.Paid, InvoicePaymentStatusPolicy.Compute(1_000, 1_000, 0, null, today).Value);
    }

    [Fact]
    public void PaymentModelIsImmutable()
    {
        Assert.True(typeof(PaymentEntry).IsSealed);
        Assert.DoesNotContain(typeof(PaymentEntry).GetProperties(), x => x.SetMethod?.IsPublic == true);
        Assert.DoesNotContain(typeof(PaymentEntry).GetMethods(), x => x.Name is "Save" or "Delete");
    }

    [Fact]
    public void InvoicePaymentStatusCannotBeManuallyOverridden()
    {
        Assert.False(typeof(Invoice).GetProperty(nameof(Invoice.Status))!.SetMethod?.IsPublic ?? false);
    }

    [Fact]
    public async Task PaymentMethodIsRequiredByService()
    {
        var validator = new RecordPaymentCommandValidator();
        FluentValidation.Results.ValidationResult result = await validator.ValidateAsync(
            new RecordPaymentCommand(Guid.NewGuid(), 100, string.Empty, string.Empty, "method-required"),
            TestContext.Current.CancellationToken);
        Assert.Contains(result.Errors, x => x.PropertyName == nameof(RecordPaymentCommand.Method));
    }

    [Fact]
    public async Task PaymentAdminRoutesCreationThroughLockedService()
    {
        MemoryInvoices repository = PaidReady();
        Result<InvoiceOperationResponse> result = await Pay(repository, 1_000, "admin-service", "ADMIN-SERVICE-1");
        Assert.True(result.IsSuccess);
        Assert.Equal("paid", result.Value.Status);
        Assert.Single(repository.Payments);
    }

    private static MemoryInvoices PaidReady()
    {
        Invoice invoice = FinanceFactory.Invoice();
        FinanceFactory.Line(invoice, 1_000);
        return MemoryInvoices.With(invoice);
    }

    private static Task<Result<InvoiceOperationResponse>> Pay(
        MemoryInvoices repository,
        long amount,
        string key,
        string reference = "") =>
        new RecordPaymentCommandHandler(repository, repository, new FakeClock(), new FakeUnitOfWork()).Handle(
            new RecordPaymentCommand(repository.Invoice!.Id, amount, "credit", reference, key),
            TestContext.Current.CancellationToken);
}
