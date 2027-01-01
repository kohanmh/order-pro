using OrderPro.BuildingBlocks.Infrastructure.Data;
using OrderPro.Modules.MarketingIntel.Domain.Campaigns;
using OrderPro.Modules.MarketingIntel.Infrastructure.Database;

namespace OrderPro.Modules.MarketingIntel.Infrastructure.Campaigns.Commands;

internal sealed class CampaignAssignmentCommandRepository(CommandRepositoryContext<MarketingIntelDbContext> context)
    : GenericCommandRepository<CampaignAssignment, Guid, MarketingIntelDbContext>(context), ICampaignAssignmentCommandRepository
{
    public Task<bool> AssignmentExistsAsync(Guid campaignId, CancellationToken cancellationToken) =>
        ExistsAsync(item => item.CampaignId == campaignId, cancellationToken);

    public async Task<IReadOnlyList<CampaignAssignment>> ListAssignmentsAsync(Guid campaignId, CancellationToken cancellationToken) =>
        await LoadAsync(item => item.CampaignId == campaignId, cancellationToken);
}
