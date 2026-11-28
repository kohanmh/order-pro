using OrderPro.Modules.Finance.Domain.Invoices;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Finance.Application.Invoices;
using OrderPro.Modules.Finance.Application.Invoices.Commands.IssueInvoice;

namespace OrderPro.Modules.Finance.UnitTests;

public sealed class InvoiceFingerprintTests
{
    private static readonly Guid Customer = Guid.NewGuid();
    private static readonly Guid Order = Guid.NewGuid();
    private static readonly Guid P1 = Guid.NewGuid();
    private static readonly Guid P2 = Guid.NewGuid();

    [Fact]
    public async Task FingerprintIsStableAndLineOrderIndependent()
    {
        IssueInvoiceCommand request = Request();
        var repository = new MemoryInvoices();
        var handler = new IssueInvoiceCommandHandler(repository, repository, new FakeClock(), new FakeUnitOfWork());
        Result<InvoiceOperationResponse> first = await handler.Handle(request, TestContext.Current.CancellationToken);
        Result<InvoiceOperationResponse> second = await handler.Handle(
            Request(currency: " IRR ", lines: [new IssueInvoiceLine(P2, 1, 50), new IssueInvoiceLine(P1, 2, 100)]),
            TestContext.Current.CancellationToken);

        Assert.True(first.IsSuccess);
        Assert.True(second.Value.Replayed);
        Assert.Equal(first.Value.InvoiceId, second.Value.InvoiceId);
    }

    [Fact]
    public async Task EveryEffectiveFieldChangesFingerprint()
    {
        IssueInvoiceCommand baseline = Request();
        IssueInvoiceCommand[] variants =
        [
            Request(customer: Guid.NewGuid()),
            Request(order: Guid.NewGuid()),
            Request(currency: "USD"),
            Request(lines: [new IssueInvoiceLine(P1, 3, 100), new IssueInvoiceLine(P2, 1, 50)]),
            Request(lines: [new IssueInvoiceLine(P1, 2, 101), new IssueInvoiceLine(P2, 1, 50)]),
            Request(lines: [new IssueInvoiceLine(Guid.NewGuid(), 2, 100), new IssueInvoiceLine(P2, 1, 50)])
        ];

        foreach (IssueInvoiceCommand variant in variants)
        {
            var repository = new MemoryInvoices();
            var handler = new IssueInvoiceCommandHandler(repository, repository, new FakeClock(), new FakeUnitOfWork());
            await handler.Handle(baseline, TestContext.Current.CancellationToken);
            Result<InvoiceOperationResponse> result = await handler.Handle(variant, TestContext.Current.CancellationToken);
            Assert.True(result.IsFailure);
            Assert.Equal(InvoiceErrors.IdempotencyConflict.Code, result.Error.Code);
        }
    }

    [Fact]
    public async Task ExactReplayReturnsOriginalInvoiceWithoutWriting()
    {
        IssueInvoiceCommand request = Request();
        var repository = new MemoryInvoices();
        var unitOfWork = new FakeUnitOfWork();
        var handler = new IssueInvoiceCommandHandler(repository, repository, new FakeClock(), unitOfWork);
        Result<InvoiceOperationResponse> first = await handler.Handle(request, TestContext.Current.CancellationToken);
        int saves = unitOfWork.SaveCount;
        Result<InvoiceOperationResponse> replay = await handler.Handle(request, TestContext.Current.CancellationToken);
        Assert.True(first.IsSuccess);
        Assert.True(replay.Value.Replayed);
        Assert.Equal(first.Value.InvoiceId, replay.Value.InvoiceId);
        Assert.Equal(saves, unitOfWork.SaveCount);
    }

    [Fact]
    public async Task ReplayConflictsWhenAnyEffectiveFieldChanges()
    {
        IssueInvoiceCommand baseline = Request();
        IssueInvoiceCommand[] variants =
        [
            Request(customer: Guid.NewGuid()),
            Request(order: Guid.NewGuid()),
            Request(currency: "USD"),
            Request(lines: [new IssueInvoiceLine(P1, 3, 100), new IssueInvoiceLine(P2, 1, 50)]),
            Request(lines: [new IssueInvoiceLine(P1, 2, 101), new IssueInvoiceLine(P2, 1, 50)]),
            Request(lines: [new IssueInvoiceLine(Guid.NewGuid(), 2, 100), new IssueInvoiceLine(P2, 1, 50)])
        ];

        foreach (IssueInvoiceCommand variant in variants)
        {
            var repository = new MemoryInvoices();
            var handler = new IssueInvoiceCommandHandler(repository, repository, new FakeClock(), new FakeUnitOfWork());
            await handler.Handle(baseline, TestContext.Current.CancellationToken);
            Result<InvoiceOperationResponse> result = await handler.Handle(variant, TestContext.Current.CancellationToken);
            Assert.False(result.IsSuccess);
            Assert.Equal(InvoiceErrors.IdempotencyConflict.Code, result.Error.Code);
        }
    }

    private static IssueInvoiceCommand Request(
        Guid? customer = null,
        Guid? order = null,
        string currency = "irr",
        IReadOnlyList<IssueInvoiceLine>? lines = null) =>
        new(
            customer ?? Customer,
            order ?? Order,
            currency,
            lines ?? [new IssueInvoiceLine(P1, 2, 100), new IssueInvoiceLine(P2, 1, 50)],
            "same-key");
}
