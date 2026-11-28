namespace OrderPro.Modules.Finance.Domain.FinanceMutationReceipts;

public interface IFinanceMutationReceiptRepository
{
    Task<FinanceMutationReceipt?> GetAsync(
        string operation,
        string idempotencyKey,
        CancellationToken cancellationToken = default);

    void Insert(FinanceMutationReceipt receipt);
}
