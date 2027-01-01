using OrderPro.Modules.MarketingIntel.Application.Segments.Queries;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.MarketingIntel.Application.Abstractions.Data;
using OrderPro.Modules.MarketingIntel.Domain;

namespace OrderPro.Modules.MarketingIntel.Application.Segments.Queries.ListSegments;

internal sealed class ListSegmentsQueryHandler(ISegmentsQueryRepository queries) : IQueryHandler<ListSegmentsQuery, IReadOnlyList<ListedSegment>>
{
    public async Task<Result<IReadOnlyList<ListedSegment>>> Handle(ListSegmentsQuery request, CancellationToken cancellationToken)
    {
        return Result.Success(await queries.ListSegmentsAsync(cancellationToken));
    }
}
