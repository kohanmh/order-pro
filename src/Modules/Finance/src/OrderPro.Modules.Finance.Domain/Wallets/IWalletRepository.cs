namespace OrderPro.Modules.Finance.Domain.Wallets;

public interface IWalletRepository
{
    Task<Wallet?> GetAsync(Guid id, CancellationToken cancellationToken = default);

    Task<Wallet?> GetByCustomerIdAsync(Guid customerId, CancellationToken cancellationToken = default);

    Task<Wallet?> LockByCustomerIdAsync(Guid customerId, CancellationToken cancellationToken = default);

    void Insert(Wallet wallet);

    void SetOriginalRowVersion(Wallet wallet, byte[] rowVersion);
}
