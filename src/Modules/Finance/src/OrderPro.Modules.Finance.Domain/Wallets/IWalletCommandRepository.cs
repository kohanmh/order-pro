namespace OrderPro.Modules.Finance.Domain.Wallets;

public interface IWalletCommandRepository : IGenericCommandRepository<Wallet, Guid>
{
    Task<Wallet?> GetByCustomerIdAsync(Guid customerId, CancellationToken cancellationToken = default);

    Task<Wallet?> LockByCustomerIdAsync(Guid customerId, CancellationToken cancellationToken = default);

    void SetOriginalRowVersion(Wallet wallet, byte[] rowVersion);
}
