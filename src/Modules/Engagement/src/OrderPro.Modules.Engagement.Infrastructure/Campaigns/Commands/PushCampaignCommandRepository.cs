using OrderPro.BuildingBlocks.Infrastructure.Data;
using OrderPro.Modules.Engagement.Domain.PushCampaigns;
using OrderPro.Modules.Engagement.Infrastructure.Database;

namespace OrderPro.Modules.Engagement.Infrastructure.Campaigns;

internal sealed class PushCampaignCommandRepository(CommandRepositoryContext<EngagementDbContext> session)
    : GenericCommandRepository<PushCampaign, Guid, EngagementDbContext>(session), IPushCampaignCommandRepository
{
    public override Task<PushCampaign?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
        LoadWithAsync(x => x.Id == id, x => x.Recipients, cancellationToken);

    public void SetOriginalRowVersion(PushCampaign campaign, byte[] rowVersion) =>
        SetOriginalValue(campaign, x => x.RowVersion, rowVersion);

    public Task<bool> ExistsAsync(Guid id, CancellationToken cancellationToken = default) =>
        ExistsAsync(x => x.Id == id, cancellationToken);
}