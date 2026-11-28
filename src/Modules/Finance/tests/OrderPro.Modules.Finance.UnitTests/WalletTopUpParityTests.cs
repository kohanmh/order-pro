
using OrderPro.Modules.Finance.Domain.Invoices.InvoiceLines;
using OrderPro.Modules.Finance.Domain.Wallets;
using OrderPro.Modules.Finance.Domain.WalletTopUpRequests;
using OrderPro.Modules.Finance.Domain.WalletTransactions;
namespace OrderPro.Modules.Finance.UnitTests;

public sealed class WalletTopUpParityTests
{
    [Fact]
    public void ApprovedTopUpCreditsWalletExactlyOnce()
    {
        var customer = Guid.NewGuid();
        var actor = Guid.NewGuid();
        Wallet wallet = FinanceFactory.Wallet(customer, 100);
        WalletTopUpRequest request = FinanceFactory.TopUp(customer, actor, 50, "submit-1");
        FinanceFactory.Ok(request.Review(true, Guid.NewGuid(), "ok", "review-1", FinanceFactory.Hash('A'), DateTime.UtcNow));
        FinanceFactory.Ok(wallet.Deposit(request.AmountMinorUnits));
        Assert.Equal(150, wallet.BalanceMinorUnits);
        Assert.True(request.Review(true, Guid.NewGuid(), "again", "review-2", FinanceFactory.Hash('B'), DateTime.UtcNow).IsFailure);
    }

    [Fact]
    public void WalletTransactionPreservesSignedDirectionAndBalance()
    {
        WalletTransaction transaction = FinanceFactory.Value(WalletTransaction.Record(
            Guid.NewGuid(),
            Guid.NewGuid(),
            WalletOperationType.Deposited,
            25,
            125,
            null,
            Guid.NewGuid(),
            "topup",
            Guid.NewGuid(),
            DateTime.UtcNow));
        Assert.True(transaction.IsCredit);
        Assert.Equal(25, transaction.SignedAmount);
        Assert.Equal(125, transaction.BalanceAfterMinorUnits);
    }

    [Fact]
    public void InvoiceItemSnapshotsNetAmount()
    {
        InvoiceLine item = FinanceFactory.Value(InvoiceLine.Create(
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            "Product",
            "SKU",
            "case",
            "Vendor",
            2,
            100,
            0,
            10,
            9,
            9));
        Assert.Equal(199, item.NetMinorUnits);
    }
}
