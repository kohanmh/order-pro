using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.Modules.MarketingIntel.Application.CampaignAssignments.ReadModels;
using OrderPro.Modules.MarketingIntel.Application.Operational.Queries.ListCampaignAssignments;

namespace OrderPro.Modules.MarketingIntel.Application.CampaignAssignments.Queries;

public interface ICampaignAssignmentsQueryRepository : IQueryRepository
{
    Task<IReadOnlyList<ListOperationalCampaignAssignmentsRow>> ListOperationalCampaignAssignmentsAsync(string? search, bool hasUserMatch, bool hasCustomerMatch, Guid[] matchedUserIds, Guid[] matchedCustomerIds, CancellationToken cancellationToken);
}
