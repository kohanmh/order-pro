using OrderPro.Modules.MarketingIntel.Application.ContentDrafts.Queries;
using OrderPro.Modules.MarketingIntel.Application.ContentDrafts.ReadModels;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Identity.PublicApi;
using OrderPro.Modules.MarketingIntel.Application.Abstractions.Identity;

namespace OrderPro.Modules.MarketingIntel.Application.ContentDrafts.Queries.ListAdminContentDrafts;

internal sealed class ListAdminContentDraftsQueryHandler(
    IContentDraftsQueryRepository queries,
    IUserDirectoryClient users,
    IIdentityUserDirectoryApi identity)
    : IQueryHandler<ListAdminContentDraftsQuery, PaginatedResult<AdminContentDraftItemResponse>>
{
    public async Task<Result<PaginatedResult<AdminContentDraftItemResponse>>> Handle(
        ListAdminContentDraftsQuery request,
        CancellationToken cancellationToken)
    {
        (int page, int pageSize, string term) = PagingNormalizer.Normalize(request.Page, request.PageSize, request.SearchTerm);
        string? search = term.Length == 0 ? null : term;

        Guid[] matchedUserIds = [];
        if (search is not null)
        {
            matchedUserIds =
            [
                .. (await identity.SearchUserIdsAsync(search, cancellationToken))
                    .Where(id => id != Guid.Empty)
                    .Distinct()
            ];
        }

        bool hasUserMatch = matchedUserIds.Length > 0;

        (int totalCount, IReadOnlyList<ListAdminContentDraftsRow> rows) = await queries.ListAdminContentDraftsAsync(search, page, pageSize, hasUserMatch, matchedUserIds, cancellationToken);

        IReadOnlyDictionary<Guid, string> userNames = await users.GetUserNamesAsync(
            [.. rows.SelectMany(UserIds).Distinct()],
            cancellationToken);

        List<AdminContentDraftItemResponse> items =
        [
            .. rows.Select(row => new AdminContentDraftItemResponse(
                row.Id,
                row.Title,
                row.Body,
                row.PolicyFlagsJson,
                row.Approved,
                CampaignOrNull(row.CampaignId, row.CampaignTitle),
                UserOrNull(row.CreatedBy, userNames),
                UserOrNull(row.ApprovedBy, userNames),
                row.ApprovedAtUtc,
                row.CreatedAtUtc))
        ];

        return new PaginatedResult<AdminContentDraftItemResponse>(items, page, pageSize, totalCount);
    }

    private static IEnumerable<Guid> UserIds(ListAdminContentDraftsRow row)
    {
        if (row.CreatedBy is Guid createdBy && createdBy != Guid.Empty)
        {
            yield return createdBy;
        }

        if (row.ApprovedBy is Guid approvedBy && approvedBy != Guid.Empty)
        {
            yield return approvedBy;
        }
    }

    private static ContentDraftCampaignRef? CampaignOrNull(Guid campaignId, string? title) =>
        campaignId == Guid.Empty ? null : new ContentDraftCampaignRef(campaignId, title ?? string.Empty);

    private static ContentDraftUserRef? UserOrNull(Guid? id, IReadOnlyDictionary<Guid, string> names)
    {
        if (id is not Guid value || value == Guid.Empty)
        {
            return null;
        }

        names.TryGetValue(value, out string? name);
        return new ContentDraftUserRef(value, name ?? string.Empty);
    }
}
