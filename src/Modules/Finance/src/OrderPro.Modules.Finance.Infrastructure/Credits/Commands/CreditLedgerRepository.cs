using OrderPro.BuildingBlocks.Infrastructure.Data;
using OrderPro.Modules.Finance.Domain.CreditLedgers;
using OrderPro.Modules.Finance.Infrastructure.Database;

namespace OrderPro.Modules.Finance.Infrastructure.Finance;

internal sealed class CreditLedgerRepository(CommandRepositoryContext<FinanceDbContext> session)
    : GenericCommandRepository<CreditLedger, Guid, FinanceDbContext>(session), ICreditLedgerCommandRepository
{
    public async Task<CreditLedger?> GetByIdempotencyKeyAsync(
        string idempotencyKey,
        CancellationToken cancellationToken = default) =>
        await FirstRelatedAsync<CreditLedger>(x => x.IdempotencyKey == idempotencyKey, cancellationToken);

}
