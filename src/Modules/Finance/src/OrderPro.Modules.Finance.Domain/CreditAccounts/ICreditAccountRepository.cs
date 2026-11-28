namespace OrderPro.Modules.Finance.Domain.CreditAccounts;

public interface ICreditAccountRepository
{
    Task<CreditAccount?> GetAsync(Guid id, CancellationToken cancellationToken = default);

    Task<CreditAccount?> GetByCustomerIdAsync(Guid customerId, CancellationToken cancellationToken = default);

    void Insert(CreditAccount account);

    void SetOriginalRowVersion(CreditAccount account, byte[] rowVersion);
}
