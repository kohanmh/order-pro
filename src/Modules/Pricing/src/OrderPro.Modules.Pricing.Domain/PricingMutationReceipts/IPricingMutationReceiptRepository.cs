namespace OrderPro.Modules.Pricing.Domain.PricingMutationReceipts;

public interface IPricingMutationReceiptRepository
{
    Task<PricingMutationReceipt?> GetByKeyAsync(string key, CancellationToken cancellationToken = default);
    void Insert(PricingMutationReceipt receipt);
}
