using OrderPro.Modules.Engagement.Domain.PushCampaigns.CampaignMutationReceipts;
using Microsoft.EntityFrameworkCore;
using OrderPro.Modules.Engagement.Infrastructure.Database;

namespace OrderPro.Modules.Engagement.Infrastructure.Campaigns;

internal sealed class CampaignMutationReceiptRepository(EngagementDbContext context)
    : ICampaignMutationReceiptRepository
{
    public Task<CampaignMutationReceipt?> GetByKeyAsync(
        string key,
        CancellationToken cancellationToken = default) =>
        context.CampaignMutationReceipts.AsNoTracking()
            .SingleOrDefaultAsync(x => x.IdempotencyKey == key, cancellationToken);

    public void Insert(CampaignMutationReceipt receipt) =>
        context.CampaignMutationReceipts.Add(receipt);

    public void DeleteByResourceId(Guid resourceId)
    {
        var receipts = context.CampaignMutationReceipts
            .Where(x => x.ResourceId == resourceId)
            .ToList();
        context.CampaignMutationReceipts.RemoveRange(receipts);
    }
}
