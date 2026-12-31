using OrderPro.BuildingBlocks.Infrastructure.Data;
using OrderPro.Modules.Finance.Domain.Wallets;
using OrderPro.Modules.Finance.Infrastructure.Database;

namespace OrderPro.Modules.Finance.Infrastructure.Finance;

internal sealed class WalletRepository(CommandRepositoryContext<FinanceDbContext> session)
    : GenericCommandRepository<Wallet, Guid, FinanceDbContext>(session), IWalletCommandRepository
{
    public async Task<Wallet?> GetByCustomerIdAsync(Guid customerId, CancellationToken cancellationToken = default) =>
        await FirstRelatedAsync<Wallet>(x => x.CustomerId == customerId, cancellationToken);

    public Task<Wallet?> LockByCustomerIdAsync(Guid customerId, CancellationToken cancellationToken = default) =>
        LoadLockedEntityAsync($"SELECT * FROM [finance].[Wallets] WITH (UPDLOCK, HOLDLOCK) WHERE [CustomerId] = {customerId}", cancellationToken);

    public void SetOriginalRowVersion(Wallet wallet, byte[] rowVersion) =>
        SetOriginalValue(wallet, x => x.RowVersion, rowVersion);
}
