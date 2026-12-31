namespace OrderPro.Modules.Finance.Domain.WalletTransactions;

public interface IWalletTransactionCommandRepository : IGenericCommandRepository<WalletTransaction, Guid>;
