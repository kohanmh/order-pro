namespace OrderPro.Modules.Finance.Domain.Wallets;

public interface IWalletTransactionRepository
{
    void Insert(WalletTransaction transaction);
}
