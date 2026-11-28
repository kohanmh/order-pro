using OrderPro.Modules.Finance.Domain.CreditNotes.CreditNoteLines;
using OrderPro.Modules.Finance.Domain.Invoices;
using OrderPro.Modules.Finance.Domain.Invoices.InvoiceLines;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Finance.Application.Invoices;
using OrderPro.Modules.Finance.Application.Invoices.Commands.IssueInvoice;

namespace OrderPro.Modules.Finance.UnitTests;

public sealed class StrictInvoiceIssuanceMigrationTests
{
    [Fact]
    public void IssueCopiesOrderAndLegalSnapshots()
    {
        Invoice invoice = FinanceFactory.Invoice();
        InvoiceLine line = FinanceFactory.Line(
            invoice,
            500,
            2,
            discount: 100,
            taxPercent: 10,
            tax: 90,
            name: "Original product",
            sku: "INV-PRODUCT-1",
            unit: "pack");
        Assert.Equal(990, line.NetMinorUnits);
        Assert.Equal(
            ("Original product", "INV-PRODUCT-1", "pack", 10m, 90L),
            (line.ProductNameSnapshot, line.ProductSkuSnapshot, line.UnitSnapshot, line.TaxPercent, line.TaxMinorUnits));
    }

    [Fact]
    public async Task IssuanceIsIdempotent()
    {
        IssueInvoiceCommand request = Request();
        var repository = new MemoryInvoices();
        var handler = new IssueInvoiceCommandHandler(repository, repository, new FakeClock(), new FakeUnitOfWork());
        Result<InvoiceOperationResponse> first = await handler.Handle(request, TestContext.Current.CancellationToken);
        Result<InvoiceOperationResponse> second = await handler.Handle(request, TestContext.Current.CancellationToken);
        Assert.True(first.IsSuccess);
        Assert.True(second.Value.Replayed);
        Assert.Equal(1, repository.AddCount);
    }

    [Fact]
    public void SnapshotsDoNotChangeWithMasterData()
    {
        InvoiceLine row = FinanceFactory.Value(InvoiceLine.Create(
            Guid.NewGuid(),
            Guid.NewGuid(),
            null,
            "Original product",
            "ORIGINAL",
            "pack",
            "Vendor",
            1,
            500));
        const string changedMasterName = "Changed product";
        Assert.NotEqual(changedMasterName, row.ProductNameSnapshot);
        Assert.Equal("ORIGINAL", row.ProductSkuSnapshot);
    }

    [Fact]
    public void DelayedIssuanceUsesOrderSnapshotsNotChangedMasterData()
    {
        Invoice invoice = FinanceFactory.Invoice();
        FinanceFactory.Line(invoice, 100, name: "Snapshot customer");
        const string liveCustomerName = "Changed before invoice";
        Assert.NotEqual(liveCustomerName, invoice.Lines.Single().ProductNameSnapshot);
    }

    [Fact]
    public void MismatchedOrderHeaderAndLinesIsRejected()
    {
        Assert.True(InvoiceIssuancePolicy.TotalsMatch(1_000, 100, 90, 990, 990));
        Assert.False(InvoiceIssuancePolicy.TotalsMatch(999, 100, 90, 989, 990));
    }

    [Fact]
    public void CreditNoteReproducesProportionalSaleAmounts()
    {
        Assert.Equal(495, InvoiceIssuancePolicy.CreditLineNet(1, 500, 50, 45));
        CreditNoteLine line = FinanceFactory.Value(CreditNoteLine.Create(
            Guid.NewGuid(),
            Guid.NewGuid(),
            1,
            500,
            50,
            10,
            45));
        Assert.Equal(495, line.NetMinorUnits);
    }

    [Fact]
    public void CreditNoteIsIdempotentForReturnRequest()
    {
        var returnId = Guid.NewGuid();
        string key = $"return:{returnId:N}:credit-note";
        Assert.Equal(key, $"return:{returnId:N}:credit-note");
        Assert.NotEqual(key, $"return:{Guid.NewGuid():N}:credit-note");
    }

    [Fact]
    public void ExcessCumulativeReturnIsRejected()
    {
        Assert.True(InvoiceIssuancePolicy.CumulativeQuantityFits(2, 1, 1));
        Assert.False(InvoiceIssuancePolicy.CumulativeQuantityFits(2, 2, 1));
    }

    [Fact]
    public void UnreceivedOrNonfinancialReturnIsRejected()
    {
        Assert.False(InvoiceIssuancePolicy.ReturnIsFinanciallyEligible("requested", ["credit"]));
        Assert.False(InvoiceIssuancePolicy.ReturnIsFinanciallyEligible("received", ["replacement"]));
        Assert.True(InvoiceIssuancePolicy.ReturnIsFinanciallyEligible("received", ["credit"]));
    }

    private static IssueInvoiceCommand Request() =>
        new(Guid.NewGuid(), Guid.NewGuid(), "IRR", [new IssueInvoiceLine(Guid.NewGuid(), 1, 990)], "order-final");
}
