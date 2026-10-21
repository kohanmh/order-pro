using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.MarketingIntel.Domain;

namespace OrderPro.Modules.MarketingIntel.Application.ContentDrafts.Queries.ListContentDrafts;

internal sealed class ListContentDraftsQueryHandler(IMarketingIntelRepository store)
    : IQueryHandler<ListContentDraftsQuery, IReadOnlyList<ListedDraft>>
{
    public async Task<Result<IReadOnlyList<ListedDraft>>> Handle(
        ListContentDraftsQuery request,
        CancellationToken cancellationToken)
    {
        IReadOnlyList<ContentDraft> rows = await store.ListDraftsAsync(request.CampaignId, cancellationToken);
        return rows.Select(Map).ToArray();
    }

    private static ListedDraft Map(ContentDraft draft) =>
        new(draft.Id, draft.CampaignId, draft.Title, draft.CreatedAtUtc, draft.Approved, draft.ApprovedBy, draft.ApprovedAtUtc);
}
