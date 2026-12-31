namespace OrderPro.Modules.Finance.Domain.CreditAccounts;

public interface ICreditAccountCommandRepository : IGenericCommandRepository<CreditAccount, Guid>
{
    Task<CreditAccount?> GetByCustomerIdAsync(Guid customerId, CancellationToken cancellationToken = default);

    void SetOriginalRowVersion(CreditAccount account, byte[] rowVersion);
}
