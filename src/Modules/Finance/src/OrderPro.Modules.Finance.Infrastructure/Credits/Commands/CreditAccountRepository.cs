using OrderPro.BuildingBlocks.Infrastructure.Data;
using OrderPro.Modules.Finance.Domain.CreditAccounts;
using OrderPro.Modules.Finance.Infrastructure.Database;

namespace OrderPro.Modules.Finance.Infrastructure.Finance;

internal sealed class CreditAccountRepository(CommandRepositoryContext<FinanceDbContext> session)
    : GenericCommandRepository<CreditAccount, Guid, FinanceDbContext>(session), ICreditAccountCommandRepository
{
    public async Task<CreditAccount?> GetByCustomerIdAsync(
        Guid customerId,
        CancellationToken cancellationToken = default) =>
        await FirstRelatedAsync<CreditAccount>(x => x.CustomerId == customerId, cancellationToken);

    public void SetOriginalRowVersion(CreditAccount account, byte[] rowVersion) =>
        SetOriginalValue(account, x => x.RowVersion, rowVersion);
}
