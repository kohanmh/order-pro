using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.MarketingIntel.Domain.Campaigns;

public interface ICampaignAssignmentCommandRepository : IGenericCommandRepository<CampaignAssignment, Guid>
{
    Task<bool> AssignmentExistsAsync(Guid campaignId, CancellationToken cancellationToken);

    Task<IReadOnlyList<CampaignAssignment>> ListAssignmentsAsync(Guid campaignId, CancellationToken cancellationToken);
}
