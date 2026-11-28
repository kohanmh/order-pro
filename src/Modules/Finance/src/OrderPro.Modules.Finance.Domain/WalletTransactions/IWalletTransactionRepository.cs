namespace OrderPro.Modules.Finance.Domain.WalletTransactions;

public interface IWalletTransactionRepository
{
    void Insert(WalletTransaction transaction);
}
