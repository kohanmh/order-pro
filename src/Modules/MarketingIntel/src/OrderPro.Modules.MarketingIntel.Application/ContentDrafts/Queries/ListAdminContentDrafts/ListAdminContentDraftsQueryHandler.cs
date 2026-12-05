using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.MarketingIntel.Application.Abstractions.Identity;

namespace OrderPro.Modules.MarketingIntel.Application.ContentDrafts.Queries.ListAdminContentDrafts;

internal sealed class ListAdminContentDraftsQueryHandler(
    IDbConnectionFactory dbConnectionFactory,
    IUserDirectoryClient users)
    : IQueryHandler<ListAdminContentDraftsQuery, PaginatedResult<AdminContentDraftItemResponse>>
{
    public async Task<Result<PaginatedResult<AdminContentDraftItemResponse>>> Handle(
        ListAdminContentDraftsQuery request,
        CancellationToken cancellationToken)
    {
        (int page, int pageSize, _) = PagingNormalizer.Normalize(request.Page, request.PageSize, string.Empty);

        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
        const string fromSql =
            """
            FROM [marketingintel].[ContentDrafts] AS d
            LEFT JOIN [marketingintel].[Campaigns] AS c ON c.Id = d.CampaignId
            """;

        int totalCount = await connection.ExecuteScalarAsync<int>(
            new CommandDefinition($"SELECT COUNT(*) {fromSql};", cancellationToken: cancellationToken));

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
                new { Offset = (page - 1) * pageSize, PageSize = pageSize },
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
