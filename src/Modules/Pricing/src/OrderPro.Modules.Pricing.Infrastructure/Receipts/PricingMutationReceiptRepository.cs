using OrderPro.Modules.Pricing.Domain.PricingMutationReceipts;
using Microsoft.EntityFrameworkCore;
using OrderPro.Modules.Pricing.Infrastructure.Database;

namespace OrderPro.Modules.Pricing.Infrastructure.Receipts;

internal sealed class PricingMutationReceiptRepository(PricingDbContext context)
    : IPricingMutationReceiptRepository
{
    public Task<PricingMutationReceipt?> GetByKeyAsync(string key, CancellationToken cancellationToken = default) =>
        context.MutationReceipts.AsNoTracking().SingleOrDefaultAsync(x => x.Key == key, cancellationToken);

    public void Insert(PricingMutationReceipt receipt) =>
        context.MutationReceipts.Add(receipt);
}
