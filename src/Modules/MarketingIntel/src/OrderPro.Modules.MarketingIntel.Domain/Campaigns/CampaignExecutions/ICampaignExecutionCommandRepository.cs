using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.MarketingIntel.Domain.Campaigns;

public interface ICampaignExecutionCommandRepository : IGenericCommandRepository<CampaignExecution, Guid>
{
    Task<bool> ExecutionExistsAsync(Guid campaignId, Guid userId, CancellationToken cancellationToken);

    Task<IReadOnlyList<CampaignExecution>> ListPendingExecutionsAsync(CancellationToken cancellationToken);
}
