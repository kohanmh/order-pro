using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Finance.Application.Invoices;
using OrderPro.Modules.Finance.Application.Invoices.Commands.ReverseInvoicePayments;
using OrderPro.Modules.Finance.Domain.Invoices;

namespace OrderPro.Modules.Finance.UnitTests;

public sealed class ReverseInvoicePaymentsTests
{
    [Fact]
    public async Task ReversesEveryRemainingPaymentAndReplaysWithoutWriting()
    {
        MemoryInvoices repository = Create();
        var unitOfWork = new FakeUnitOfWork();
        var handler = new ReverseInvoicePaymentsCommandHandler(repository, repository, new FakeClock(), unitOfWork);
        var command = new ReverseInvoicePaymentsCommand(repository.Invoice!.Id, "order cancelled", "cancel:1");

        Result<InvoiceOperationResponse> first = await handler.Handle(command, TestContext.Current.CancellationToken);
        int saves = unitOfWork.SaveCount;
        Result<InvoiceOperationResponse> replay = await handler.Handle(command, TestContext.Current.CancellationToken);

        Assert.True(first.IsSuccess);
        Assert.Equal(0, first.Value.PaidMinorUnits);
        Assert.Equal(2, repository.Reversals.Count);
        Assert.Equal(2, saves);
        Assert.True(replay.IsSuccess);
        Assert.True(replay.Value.Replayed);
        Assert.Equal(saves, unitOfWork.SaveCount);
    }

    [Fact]
    public async Task ReusingBatchKeyWithAnotherReasonConflicts()
    {
        MemoryInvoices repository = Create();
        var handler = new ReverseInvoicePaymentsCommandHandler(repository, repository, new FakeClock(), new FakeUnitOfWork());
        await handler.Handle(
            new ReverseInvoicePaymentsCommand(repository.Invoice!.Id, "cancelled", "cancel:2"),
            TestContext.Current.CancellationToken);

        Result<InvoiceOperationResponse> result = await handler.Handle(
            new ReverseInvoicePaymentsCommand(repository.Invoice.Id, "fraud", "cancel:2"),
            TestContext.Current.CancellationToken);

        Assert.True(result.IsFailure);
        Assert.Equal(InvoiceErrors.IdempotencyConflict.Code, result.Error.Code);
    }

    private static MemoryInvoices Create()
    {
        Invoice invoice = FinanceFactory.Invoice();
        FinanceFactory.Line(invoice, 200);
        var repository = MemoryInvoices.With(invoice);
        repository.AddPayment(150, "pay:1");
        repository.AddPayment(50, "pay:2");
        return repository;
    }
}
