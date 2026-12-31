namespace OrderPro.Modules.Finance.Domain.WalletLedgers;

public interface IWalletLedgerCommandRepository : IGenericCommandRepository<WalletLedger, Guid>
{
    Task<WalletLedger?> GetByIdempotencyKeyAsync(string idempotencyKey, CancellationToken cancellationToken = default);

}
