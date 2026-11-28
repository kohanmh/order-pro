namespace OrderPro.Modules.Finance.Domain.WalletLedgers;

public interface IWalletLedgerRepository
{
    Task<WalletLedger?> GetByIdempotencyKeyAsync(string idempotencyKey, CancellationToken cancellationToken = default);

    void Insert(WalletLedger ledger);
}
