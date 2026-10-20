using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.MarketingIntel.Application.Abstractions.Data;
using OrderPro.Modules.MarketingIntel.Domain;

namespace OrderPro.Modules.MarketingIntel.Application.ContentDrafts.Queries;

public sealed record ListedDraft(
    Guid Id,
    Guid CampaignId,
    string Title,
    DateTime CreatedAtUtc,
    bool Approved,
    Guid? ApprovedBy,
    DateTime? ApprovedAtUtc);
public sealed record ListContentDraftsQuery(Guid CampaignId) : IQuery<IReadOnlyList<ListedDraft>>;

internal sealed class ListContentDraftsQueryHandler(IMarketingIntelRepository store)
    : IQueryHandler<ListContentDraftsQuery, IReadOnlyList<ListedDraft>>
{
    public async Task<Result<IReadOnlyList<ListedDraft>>> Handle(ListContentDraftsQuery request, CancellationToken cancellationToken)
    {
        IReadOnlyList<ContentDraft> rows = await store.ListDraftsAsync(request.CampaignId, cancellationToken);
        return rows.Select(IntelDraftMaps.MapDraft).ToArray();
    }
}

public sealed record GetContentDraftQuery(Guid Id) : IQuery<ListedDraft>;

internal sealed class GetContentDraftQueryHandler(IMarketingIntelRepository store) : IQueryHandler<GetContentDraftQuery, ListedDraft>
{
    public async Task<Result<ListedDraft>> Handle(GetContentDraftQuery request, CancellationToken cancellationToken)
    {
        ContentDraft? draft = await store.GetDraftAsync(request.Id, cancellationToken);
        return draft is null
            ? Result.Failure<ListedDraft>(MarketingIntelErrors.NotFound)
            : IntelDraftMaps.MapDraft(draft);
    }
}

internal static class IntelDraftMaps
{
    public static ListedDraft MapDraft(ContentDraft draft) =>
        new(draft.Id, draft.CampaignId, draft.Title, draft.CreatedAtUtc, draft.Approved, draft.ApprovedBy, draft.ApprovedAtUtc);
}
