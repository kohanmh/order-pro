using OrderPro.BuildingBlocks.Infrastructure.Data;
using OrderPro.Modules.MarketingIntel.Domain.Segments;
using OrderPro.Modules.MarketingIntel.Infrastructure.Database;

namespace OrderPro.Modules.MarketingIntel.Infrastructure.Segments.Commands;

internal sealed class SegmentMembershipCommandRepository(CommandRepositoryContext<MarketingIntelDbContext> context)
    : GenericCommandRepository<SegmentMembership, Guid, MarketingIntelDbContext>(context), ISegmentMembershipCommandRepository
{
    public Task<bool> MembershipExistsAsync(Guid segmentId, Guid userId, CancellationToken cancellationToken) =>
        ExistsAsync(item => item.SegmentId == segmentId && item.UserId == userId, cancellationToken);

    public Task<bool> MembershipExistsAsync(Guid segmentId, Guid userId, Guid exceptId, CancellationToken cancellationToken) =>
        ExistsAsync(
            item => item.SegmentId == segmentId && item.UserId == userId && item.Id != exceptId,
            cancellationToken);

    public async Task<IReadOnlyList<Guid>> GetMemberIdsAsync(Guid segmentId, CancellationToken cancellationToken) =>
        await ProjectAsync(item => item.SegmentId == segmentId, item => item.UserId, cancellationToken);
}
