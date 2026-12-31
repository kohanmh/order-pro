using OrderPro.BuildingBlocks.Infrastructure.Data;
using OrderPro.Modules.Finance.Domain.WalletLedgers;
using OrderPro.Modules.Finance.Domain.Wallets;
using OrderPro.Modules.Finance.Infrastructure.Database;

namespace OrderPro.Modules.Finance.Infrastructure.Finance;

internal sealed class WalletLedgerRepository(CommandRepositoryContext<FinanceDbContext> session)
    : GenericCommandRepository<WalletLedger, Guid, FinanceDbContext>(session), IWalletLedgerCommandRepository
{
    public async Task<WalletLedger?> GetByIdempotencyKeyAsync(
        string idempotencyKey,
        CancellationToken cancellationToken = default) =>
        await FirstRelatedAsync<WalletLedger>(x => x.IdempotencyKey == idempotencyKey, cancellationToken);

}
