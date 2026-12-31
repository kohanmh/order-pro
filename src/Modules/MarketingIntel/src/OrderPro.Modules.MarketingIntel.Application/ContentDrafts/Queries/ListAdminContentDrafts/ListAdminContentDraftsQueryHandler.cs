using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Identity.PublicApi;
using OrderPro.Modules.MarketingIntel.Application.Abstractions.Identity;

namespace OrderPro.Modules.MarketingIntel.Application.ContentDrafts.Queries.ListAdminContentDrafts;

internal sealed class ListAdminContentDraftsQueryHandler(
    IDbConnectionFactory dbConnectionFactory,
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

        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
        const string fromSql =
            """
            FROM [marketingintel].[ContentDrafts] AS d
            LEFT JOIN [marketingintel].[Campaigns] AS c ON c.Id = d.CampaignId
            WHERE (
                    @Search IS NULL
                    OR CONVERT(nvarchar(36), d.Id) LIKE N'%' + @Search + N'%'
                    OR LOWER(d.Title) LIKE N'%' + LOWER(@Search) + N'%'
                    OR LOWER(d.Body) LIKE N'%' + LOWER(@Search) + N'%'
                    OR LOWER(ISNULL(c.Title, N'')) LIKE N'%' + LOWER(@Search) + N'%'
                    OR CONVERT(nvarchar(36), d.CreatedBy) LIKE N'%' + @Search + N'%'
                    OR CONVERT(nvarchar(36), d.ApprovedBy) LIKE N'%' + @Search + N'%'
                    OR (@HasUserMatch = 1 AND (d.CreatedBy IN @UserIds OR d.ApprovedBy IN @UserIds))
                  )
            """;
        var parameters = new
        {
            Search = search,
            HasUserMatch = hasUserMatch ? 1 : 0,
            UserIds = hasUserMatch ? matchedUserIds : [Guid.Empty],
            Offset = (page - 1) * pageSize,
            PageSize = pageSize
        };

        int totalCount = await connection.ExecuteScalarAsync<int>(
            new CommandDefinition($"SELECT COUNT(*) {fromSql};", parameters, cancellationToken: cancellationToken));

        const string dataSql =
            $"""
            SELECT
                d.Id,
                d.Title,
                d.Body,
                d.PolicyFlagsJson,
                d.Approved,
                d.CampaignId,
                c.Title AS CampaignTitle,
                d.CreatedBy,
                d.ApprovedBy,
                d.ApprovedAtUtc,
                d.CreatedAtUtc
            {fromSql}
            ORDER BY d.CreatedAtUtc DESC, d.Id DESC
            OFFSET @Offset ROWS FETCH NEXT @PageSize ROWS ONLY;
            """;

        List<DraftRow> rows = (await connection.QueryAsync<DraftRow>(
            new CommandDefinition(
                dataSql,
                parameters,
                cancellationToken: cancellationToken))).AsList();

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

    private static IEnumerable<Guid> UserIds(DraftRow row)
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

    private sealed record DraftRow(
        Guid Id,
        string Title,
        string Body,
        string PolicyFlagsJson,
        bool Approved,
        Guid CampaignId,
        string? CampaignTitle,
        Guid? CreatedBy,
        Guid? ApprovedBy,
        DateTime? ApprovedAtUtc,
        DateTime CreatedAtUtc);
}
