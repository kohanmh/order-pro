namespace OrderPro.Modules.Finance.Domain.Credits;

public interface ICreditLedgerRepository
{
    Task<CreditLedger?> GetByIdempotencyKeyAsync(string idempotencyKey, CancellationToken cancellationToken = default);

    void Insert(CreditLedger ledger);
}
