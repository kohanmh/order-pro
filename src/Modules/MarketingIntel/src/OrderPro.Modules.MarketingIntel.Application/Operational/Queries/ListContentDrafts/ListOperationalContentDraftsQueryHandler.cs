using OrderPro.Modules.MarketingIntel.Application.ContentDrafts.Queries;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.MarketingIntel.Domain;

namespace OrderPro.Modules.MarketingIntel.Application.Operational.Queries.ListContentDrafts;

internal sealed class ListOperationalContentDraftsQueryHandler(IContentDraftsQueryRepository queries)
    : IQueryHandler<ListOperationalContentDraftsQuery, IReadOnlyList<OperationalRecord>>
{
    public async Task<Result<IReadOnlyList<OperationalRecord>>> Handle(
        ListOperationalContentDraftsQuery request,
        CancellationToken cancellationToken)
    {
        return Result.Success(await queries.ListOperationalDraftsAsync(cancellationToken));
    }
}
