using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.MarketingIntel.Domain.Segments;

public interface ISegmentDefinitionCommandRepository : IGenericCommandRepository<SegmentDefinition, Guid>
{
    Task DeleteWithMembershipsAsync(SegmentDefinition segment, CancellationToken cancellationToken);
}
