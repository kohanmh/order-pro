using OrderPro.BuildingBlocks.Infrastructure.Data;
using OrderPro.Modules.MarketingIntel.Domain.Campaigns;
using OrderPro.Modules.MarketingIntel.Infrastructure.Database;

namespace OrderPro.Modules.MarketingIntel.Infrastructure.Campaigns.CampaignExecutions.Commands;

internal sealed class CampaignExecutionCommandRepository(CommandRepositoryContext<MarketingIntelDbContext> context)
    : GenericCommandRepository<CampaignExecution, Guid, MarketingIntelDbContext>(context), ICampaignExecutionCommandRepository
{
    public Task<bool> ExecutionExistsAsync(Guid campaignId, Guid userId, CancellationToken cancellationToken) =>
        ExistsAsync(item => item.CampaignId == campaignId && item.UserId == userId, cancellationToken);

    public async Task<IReadOnlyList<CampaignExecution>> ListPendingExecutionsAsync(CancellationToken cancellationToken) =>
        await LoadAsync(item => item.Status == ExecutionStatus.Pending, cancellationToken);
}
