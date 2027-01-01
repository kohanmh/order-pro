using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.Modules.MarketingIntel.Application.Operational.Queries;
using OrderPro.Modules.MarketingIntel.Application.SegmentMemberships.Queries.GetAdminSegmentMemberships;
using OrderPro.Modules.MarketingIntel.Application.SegmentMemberships.Queries.GetSegmentMembership;
using OrderPro.Modules.MarketingIntel.Application.SegmentMemberships.Queries.ListSegmentMembers;

namespace OrderPro.Modules.MarketingIntel.Application.SegmentMemberships.Queries;

public interface ISegmentMembershipsQueryRepository : IQueryRepository
{
    Task<(int TotalCount, IReadOnlyList<AdminSegmentMembershipItemResponse> Rows)> GetAdminSegmentMembershipsAsync(string? search, int page, int pageSize, bool hasUserMatch, bool hasCustomerMatch, Guid[] matchedUserIds, Guid[] matchedCustomerIds, CancellationToken cancellationToken);

    Task<SegmentMembershipResponse?> GetSegmentMembershipAsync(Guid id, CancellationToken cancellationToken);

    Task<IReadOnlyList<Guid>?> ListSegmentMembersAsync(Guid requestedSegmentId, CancellationToken cancellationToken);

    Task<IReadOnlyList<Guid>> ListSegmentIdsForUserAsync(Guid userId, CancellationToken cancellationToken);

    Task<IReadOnlyList<OperationalRecord>> ListOperationalMembershipsAsync(CancellationToken cancellationToken);
}
