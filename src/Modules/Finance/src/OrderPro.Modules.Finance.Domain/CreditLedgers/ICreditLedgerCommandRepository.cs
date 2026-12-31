namespace OrderPro.Modules.Finance.Domain.CreditLedgers;

public interface ICreditLedgerCommandRepository : IGenericCommandRepository<CreditLedger, Guid>
{
    Task<CreditLedger?> GetByIdempotencyKeyAsync(string idempotencyKey, CancellationToken cancellationToken = default);

}
