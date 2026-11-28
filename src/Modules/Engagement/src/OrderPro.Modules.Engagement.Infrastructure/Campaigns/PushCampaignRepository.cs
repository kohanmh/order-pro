using OrderPro.Modules.Engagement.Domain.PushCampaigns;
using Microsoft.EntityFrameworkCore;
using OrderPro.Modules.Engagement.Infrastructure.Database;

namespace OrderPro.Modules.Engagement.Infrastructure.Campaigns;

internal sealed class PushCampaignRepository(EngagementDbContext context) : IPushCampaignRepository
{
    public async Task<PushCampaign?> GetAsync(Guid id, CancellationToken cancellationToken = default) =>
        await context.PushCampaigns
            .Include(x => x.Recipients)
            .FirstOrDefaultAsync(x => x.Id == id, cancellationToken);

    public void Insert(PushCampaign campaign) => context.PushCampaigns.Add(campaign);

    public void Delete(PushCampaign campaign) => context.PushCampaigns.Remove(campaign);

    public void SetOriginalRowVersion(PushCampaign campaign, byte[] rowVersion) =>
        context.Entry(campaign).Property(x => x.RowVersion).OriginalValue = rowVersion;

    public Task<bool> ExistsAsync(Guid id, CancellationToken cancellationToken = default) =>
        context.PushCampaigns.AnyAsync(x => x.Id == id, cancellationToken);
}
