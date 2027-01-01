using OrderPro.BuildingBlocks.Infrastructure.Data;
using OrderPro.Modules.MarketingIntel.Domain.Segments;
using OrderPro.Modules.MarketingIntel.Infrastructure.Database;

namespace OrderPro.Modules.MarketingIntel.Infrastructure.Segments.Commands;

internal sealed class SegmentDefinitionCommandRepository(CommandRepositoryContext<MarketingIntelDbContext> context)
    : GenericCommandRepository<SegmentDefinition, Guid, MarketingIntelDbContext>(context), ISegmentDefinitionCommandRepository
{
    public async Task DeleteWithMembershipsAsync(SegmentDefinition segment, CancellationToken cancellationToken)
    {
        List<SegmentMembership> memberships = await LoadRelatedAsync<SegmentMembership>(item => item.SegmentId == segment.Id, cancellationToken);
        RemoveRelatedRange(memberships);
        Delete(segment);
    }
}
