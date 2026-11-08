using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Finance.Application.Invoices;
using OrderPro.Modules.Finance.Application.Invoices.Commands.RecordPayment;
using OrderPro.Modules.Finance.Domain.Invoices;

namespace OrderPro.Modules.Finance.UnitTests;

public sealed class PaymentCallbackIdempotencyTests
{
    [Fact]
    public async Task Repeated_gateway_callback_records_one_payment_only()
    {
        Invoice invoice = FinanceFactory.Invoice();
        FinanceFactory.Line(invoice, 100);
        var invoices = MemoryInvoices.With(invoice);
        var clock = new FakeClock
        {
            UtcNow = new DateTime(2026, 11, 8, 8, 0, 0, DateTimeKind.Utc)
        };
        var unitOfWork = new FakeUnitOfWork();
        var handler = new RecordPaymentCommandHandler(
            invoices,
            invoices,
            clock,
            unitOfWork);
        var command = new RecordPaymentCommand(
            invoice.Id,
            100,
            "sandbox",
            "callback-1",
            "gateway-callback-1");

        Result<InvoiceOperationResponse> first = await handler.Handle(
            command,
            TestContext.Current.CancellationToken);
        Result<InvoiceOperationResponse> second = await handler.Handle(
            command,
            TestContext.Current.CancellationToken);

        Assert.True(first.IsSuccess);
        Assert.True(second.IsSuccess);
        Assert.True(second.Value.Replayed);
        Assert.Single(invoices.Payments);
        Assert.Equal(100, invoice.PaidMinorUnits);
        Assert.Equal(1, unitOfWork.SaveCount);
    }

    [Fact]
    public async Task Reusing_callback_key_with_different_amount_is_rejected()
    {
        Invoice invoice = FinanceFactory.Invoice();
        FinanceFactory.Line(invoice, 100);
        var invoices = MemoryInvoices.With(invoice);
        var handler = new RecordPaymentCommandHandler(
            invoices,
            invoices,
            new FakeClock(),
            new FakeUnitOfWork());
        var first = new RecordPaymentCommand(invoice.Id, 50, "sandbox", "callback-2", "gateway-callback-2");
        var conflicting = new RecordPaymentCommand(invoice.Id, 60, "sandbox", "callback-2", "gateway-callback-2");

        Assert.True((await handler.Handle(first, TestContext.Current.CancellationToken)).IsSuccess);
        Result<InvoiceOperationResponse> result = await handler.Handle(
            conflicting,
            TestContext.Current.CancellationToken);

        Assert.True(result.IsFailure);
        Assert.Equal(InvoiceErrors.IdempotencyConflict, result.Error);
        Assert.Single(invoices.Payments);
        Assert.Equal(50, invoice.PaidMinorUnits);
    }
}
