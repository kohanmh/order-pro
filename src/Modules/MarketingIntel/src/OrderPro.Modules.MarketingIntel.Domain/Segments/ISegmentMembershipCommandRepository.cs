using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.MarketingIntel.Domain.Segments;

public interface ISegmentMembershipCommandRepository : IGenericCommandRepository<SegmentMembership, Guid>
{
    Task<bool> MembershipExistsAsync(Guid segmentId, Guid userId, CancellationToken cancellationToken);

    Task<bool> MembershipExistsAsync(Guid segmentId, Guid userId, Guid exceptId, CancellationToken cancellationToken);

    Task<IReadOnlyList<Guid>> GetMemberIdsAsync(Guid segmentId, CancellationToken cancellationToken);
}
