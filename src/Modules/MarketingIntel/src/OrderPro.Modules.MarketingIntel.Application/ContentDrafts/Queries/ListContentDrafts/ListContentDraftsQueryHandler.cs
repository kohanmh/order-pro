using OrderPro.Modules.MarketingIntel.Application.ContentDrafts.Queries;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.MarketingIntel.Domain;

namespace OrderPro.Modules.MarketingIntel.Application.ContentDrafts.Queries.ListContentDrafts;

internal sealed class ListContentDraftsQueryHandler(IContentDraftsQueryRepository queries)
    : IQueryHandler<ListContentDraftsQuery, IReadOnlyList<ListedDraft>>
{
    public async Task<Result<IReadOnlyList<ListedDraft>>> Handle(
        ListContentDraftsQuery request,
        CancellationToken cancellationToken)
    {
        return Result.Success(await queries.ListDraftsAsync(request.CampaignId, cancellationToken));
    }
}
