using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.MarketingIntel.Application.Abstractions.Data;
using OrderPro.Modules.MarketingIntel.Domain;

namespace OrderPro.Modules.MarketingIntel.Application.Segments.Queries;

public sealed record ListedSegment(Guid Id, string Name, string QueryDefinition, DateTime CreatedAtUtc);
public sealed record ListSegmentsQuery : IQuery<IReadOnlyList<ListedSegment>>;

internal sealed class ListSegmentsQueryHandler(IMarketingIntelRepository store) : IQueryHandler<ListSegmentsQuery, IReadOnlyList<ListedSegment>>
{
    public async Task<Result<IReadOnlyList<ListedSegment>>> Handle(ListSegmentsQuery request, CancellationToken cancellationToken)
    {
        IReadOnlyList<SegmentDefinition> rows = await store.ListSegmentsAsync(cancellationToken);
        return rows.Select(item => new ListedSegment(item.Id, item.Name, item.RuleJson, item.CreatedAtUtc)).ToArray();
    }
}
