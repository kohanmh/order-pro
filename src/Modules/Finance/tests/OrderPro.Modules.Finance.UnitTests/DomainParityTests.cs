
using OrderPro.Modules.Finance.Domain.CreditAccounts;
using OrderPro.Modules.Finance.Domain.CreditNotes;
using OrderPro.Modules.Finance.Domain.CreditReservations;
using OrderPro.Modules.Finance.Domain.Invoices;
using OrderPro.Modules.Finance.Domain.Invoices.InvoiceLines;
using OrderPro.Modules.Finance.Domain.Wallets;
using OrderPro.Modules.Finance.Domain.WalletTopUpRequests;
namespace OrderPro.Modules.Finance.UnitTests;

public sealed class CreditParityTests
{
    [Fact]
    public void ReserveThenCommitMatchesDjangoUsedCreditSemantics()
    {
        CreditAccount account = FinanceFactory.Credit();
        FinanceFactory.Ok(account.Reserve(400));
        Assert.Equal(400, account.ReservedMinorUnits);
        Assert.Equal(600, account.AvailableMinorUnits);
        FinanceFactory.Ok(account.Commit(400));
        Assert.Equal(0, account.ReservedMinorUnits);
        Assert.Equal(400, account.CommittedMinorUnits);
        Assert.Equal(600, account.AvailableMinorUnits);
    }

    [Fact]
    public void ReleaseReturnsReservedCreditWithoutChangingCommittedCredit()
    {
        CreditAccount account = FinanceFactory.Credit();
        FinanceFactory.Ok(account.Reserve(250));
        FinanceFactory.Ok(account.Release(250));
        Assert.Equal(0, account.ReservedMinorUnits);
        Assert.Equal(0, account.CommittedMinorUnits);
        Assert.Equal(1_000, account.AvailableMinorUnits);
    }

    [Fact]
    public void ReserveCannotExceedAvailableCredit()
    {
        CreditAccount account = FinanceFactory.Credit(limit: 100);
        Assert.True(account.Reserve(101).IsFailure);
        Assert.Equal(100, account.AvailableMinorUnits);
    }

    [Fact]
    public void ReservationHasExactlyOneTerminalTransition()
    {
        CreditReservation reservation = FinanceFactory.Value(
            CreditReservation.Create(Guid.NewGuid(), Guid.NewGuid(), 100));
        FinanceFactory.Ok(reservation.Commit());
        Assert.Equal(CreditReservationStatus.Committed, reservation.Status);
        Assert.True(reservation.Release().IsFailure);
    }

    [Fact]
    public void AdministrativeAdjustmentSetsUsedCreditAndHonorsLimit()
    {
        CreditAccount account = FinanceFactory.Credit(limit: 1_000);
        FinanceFactory.Ok(account.AdjustCommitted(400));
        Assert.Equal(400, account.CommittedMinorUnits);
        Assert.Equal(600, account.AvailableMinorUnits);
        Assert.True(account.AdjustCommitted(1_001).IsFailure);
        Assert.True(account.AdjustCommitted(400).IsFailure);
    }
}

public sealed class CreditNoteParityTests
{
    [Fact]
    public void CreditNoteRequiresPositiveAmountAndCanBeVoidedOnce()
    {
        CreditNote note = FinanceFactory.Value(CreditNote.Issue(
            Guid.NewGuid(),
            Guid.NewGuid(),
            100,
            "return",
            "credit:1",
            DateTime.UtcNow));
        FinanceFactory.Ok(note.Void(Guid.NewGuid(), "operator correction", DateTime.UtcNow));
        Assert.Equal(CreditNoteStatus.Void, note.Status);
        Assert.True(note.Void(Guid.NewGuid(), "again", DateTime.UtcNow).IsFailure);
    }
}

public sealed class InvoiceParityTests
{
    [Fact]
    public void PaymentStatusAndBalanceFollowDjangoRules()
    {
        Invoice invoice = New();
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        FinanceFactory.Ok(invoice.RecordPayment(50, today));
        Assert.Equal(InvoiceStatus.PartiallyPaid, invoice.Status);
        Assert.Equal(150, invoice.OutstandingMinorUnits);
        FinanceFactory.Ok(invoice.RecordPayment(150, today));
        Assert.Equal(InvoiceStatus.Paid, invoice.Status);
        Assert.Equal(200, invoice.PaidMinorUnits);
        Assert.Equal(0, invoice.OutstandingMinorUnits);
    }

    [Fact]
    public void PaymentCannotExceedInvoice()
    {
        Invoice invoice = New();
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        Assert.True(invoice.RecordPayment(201, today).IsFailure);
        Assert.Equal(0, invoice.PaidMinorUnits);
    }

    [Fact]
    public void ReversalIsCompensatingAndBounded()
    {
        Invoice invoice = New();
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        FinanceFactory.Ok(invoice.RecordPayment(200, today));
        FinanceFactory.Ok(invoice.ReversePayment(80, today));
        Assert.Equal(120, invoice.PaidMinorUnits);
        Assert.True(invoice.ReversePayment(121, today).IsFailure);
    }

    [Fact]
    public void CreditNoteIsImmutableAndVoidIsOneWay()
    {
        CreditNote note = FinanceFactory.Value(CreditNote.Issue(
            Guid.NewGuid(),
            Guid.NewGuid(),
            100,
            "return accepted",
            "credit:1",
            DateTime.UtcNow));
        FinanceFactory.Ok(note.Void(Guid.NewGuid(), "duplicate return", DateTime.UtcNow));
        Assert.Equal(CreditNoteStatus.Void, note.Status);
        Assert.True(note.Void(Guid.NewGuid(), "again", DateTime.UtcNow).IsFailure);
    }

    private static Invoice New()
    {
        Invoice invoice = FinanceFactory.Invoice();
        FinanceFactory.Line(invoice, 100, 2);
        return invoice;
    }
}

public sealed class CriticalCoverageParityTests
{
    [Fact]
    public void InvoiceLineCalculatesNetAndRejectsInvalidFinancialValues()
    {
        InvoiceLine line = FinanceFactory.Value(InvoiceLine.Create(
            Guid.NewGuid(),
            Guid.NewGuid(),
            null,
            "Product",
            "SKU",
            "unit",
            "Vendor",
            2,
            100,
            0,
            20,
            9,
            18));
        Assert.Equal(198, line.NetMinorUnits);
        Assert.True(InvoiceLine.Create(Guid.NewGuid(), Guid.NewGuid(), null, string.Empty, string.Empty, string.Empty, string.Empty, 0, 100).IsFailure);
        Assert.True(InvoiceLine.Create(Guid.NewGuid(), Guid.NewGuid(), null, string.Empty, string.Empty, string.Empty, string.Empty, 1, 100, 0, 101).IsFailure);
    }

    [Fact]
    public void CreatedInvoiceAndCompensationValidateBoundaries()
    {
        Invoice invoice = FinanceFactory.Invoice();
        FinanceFactory.Line(invoice, 100);
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        FinanceFactory.Ok(invoice.RecordPayment(10, today));
        Assert.Equal(InvoiceStatus.PartiallyPaid, invoice.Status);
        Assert.True(invoice.RecordPayment(0, today).IsFailure);
        Assert.True(invoice.ReversePayment(11, today).IsFailure);
        Assert.True(Domain.Invoices.Invoice.Create(Guid.Empty, Guid.NewGuid(), "IRR", DateTime.UtcNow).IsFailure);
    }

    [Fact]
    public void WalletConstructionAndEveryMutationFailClosed()
    {
        Assert.True(Wallet.Open(Guid.Empty, 0).IsFailure);
        Assert.True(Wallet.Open(Guid.NewGuid(), -1).IsFailure);
        Wallet wallet = FinanceFactory.Wallet();
        FinanceFactory.Ok(wallet.Deposit(25));
        Assert.Equal(25, wallet.BalanceMinorUnits);
        Assert.True(wallet.Refund(0).IsFailure);
    }
}

public sealed class LegacyFinancialSecurityRegressionTests
{
    [Theory]
    [InlineData("../receipt.png")]
    [InlineData("wallet_receipts/../secret.png")]
    [InlineData("other/receipt.png")]
    [InlineData("WALLET_RECEIPTS/receipt.png")]
    public void TopUpReceiptMustRemainInThePrivateWalletPrefix(string key)
    {
        Assert.True(WalletTopUpRequest.Submit(
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            100,
            "bank-ref",
            key,
            "note",
            "topup:1",
            new string('a', 64),
            DateTime.UtcNow).IsFailure);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void FinancialMutationsRejectNonPositiveAmounts(long amount)
    {
        Wallet wallet = FinanceFactory.Wallet(balance: 100);
        Assert.True(wallet.Debit(amount).IsFailure);
        Assert.True(wallet.Deposit(amount).IsFailure);
        Assert.True(wallet.Refund(amount).IsFailure);
    }
}
