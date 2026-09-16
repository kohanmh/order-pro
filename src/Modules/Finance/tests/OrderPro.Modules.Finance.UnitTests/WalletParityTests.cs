using OrderPro.Modules.Finance.Domain.Wallets;

namespace OrderPro.Modules.Finance.UnitTests;

public sealed class WalletParityTests
{
    [Fact]
    public void DebitAndRefundMirrorDjangoBalanceRules()
    {
        Wallet wallet = FinanceFactory.Wallet(balance: 500);
        FinanceFactory.Ok(wallet.Debit(300));
        Assert.Equal(200, wallet.BalanceMinorUnits);
        FinanceFactory.Ok(wallet.Refund(300));
        Assert.Equal(500, wallet.BalanceMinorUnits);
    }

    [Fact]
    public void DebitCannotOverdraw()
    {
        Wallet wallet = FinanceFactory.Wallet(balance: 100);
        Assert.True(wallet.Debit(101).IsFailure);
        Assert.Equal(100, wallet.BalanceMinorUnits);
    }

    [Fact]
    public void AdministrativeWithdrawalUsesDebitRules()
    {
        Wallet wallet = FinanceFactory.Wallet(balance: 100);
        FinanceFactory.Ok(wallet.Debit(40));
        Assert.Equal(60, wallet.BalanceMinorUnits);
        FinanceFactory.Ok(wallet.Refund(20));
        Assert.Equal(80, wallet.BalanceMinorUnits);
    }

    [Fact]
    public void AdministrativeDepositCreditsOnlyAnActiveWallet()
    {
        Wallet wallet = FinanceFactory.Wallet(balance: 100);
        FinanceFactory.Ok(wallet.Deposit(25));
        Assert.Equal(125, wallet.BalanceMinorUnits);
        Assert.True(wallet.IsActive);
    }
}
