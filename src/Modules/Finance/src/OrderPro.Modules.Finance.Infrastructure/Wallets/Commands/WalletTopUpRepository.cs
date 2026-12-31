using OrderPro.BuildingBlocks.Infrastructure.Data;
using OrderPro.Modules.Finance.Domain.Wallets;
using OrderPro.Modules.Finance.Domain.WalletTopUpRequests;
using OrderPro.Modules.Finance.Infrastructure.Database;

namespace OrderPro.Modules.Finance.Infrastructure.Finance;

internal sealed class WalletTopUpRepository(CommandRepositoryContext<FinanceDbContext> session)
    : GenericCommandRepository<WalletTopUpRequest, Guid, FinanceDbContext>(session), IWalletTopUpCommandRepository
{
    public async Task<WalletTopUpRequest?> GetByIdempotencyKeyAsync(
        string idempotencyKey,
        CancellationToken cancellationToken = default) =>
        await FirstRelatedAsync<WalletTopUpRequest>(x => x.IdempotencyKey == idempotencyKey, cancellationToken);

    public void SetOriginalRowVersion(WalletTopUpRequest request, byte[] rowVersion) =>
        SetOriginalValue(request, x => x.RowVersion, rowVersion);
}
