using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.MarketingIntel.Application.Campaigns.Queries.GetCampaign;

namespace OrderPro.Modules.MarketingIntel.Application.Campaigns.Queries.ListCampaigns;

internal sealed class ListCampaignsQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<ListCampaignsQuery, PaginatedResult<ListedCampaign>>
{
    public async Task<Result<PaginatedResult<ListedCampaign>>> Handle(
        ListCampaignsQuery request,
        CancellationToken cancellationToken)
    {
        (int page, int pageSize, string term) = PagingNormalizer.Normalize(request.Page, request.PageSize, request.SearchTerm);
        string? search = term.Length == 0 ? null : term;

        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
        const string fromSql =
            """
            FROM [marketingintel].[Campaigns] AS c
            LEFT JOIN [marketingintel].[Segments] AS s ON s.Id = c.SegmentId
            WHERE (
                    @Search IS NULL
                    OR CONVERT(nvarchar(36), c.Id) LIKE N'%' + @Search + N'%'
                    OR LOWER(c.Title) LIKE N'%' + LOWER(@Search) + N'%'
                    OR LOWER(c.Channel) LIKE N'%' + LOWER(@Search) + N'%'
                    OR LOWER(c.Status) LIKE N'%' + LOWER(@Search) + N'%'
                    OR LOWER(ISNULL(s.Name, N'')) LIKE N'%' + LOWER(@Search) + N'%'
                    OR LOWER(c.Hypothesis) LIKE N'%' + LOWER(@Search) + N'%'
                    OR LOWER(c.KpiName) LIKE N'%' + LOWER(@Search) + N'%'
                    OR LOWER(c.ScenarioType) LIKE N'%' + LOWER(@Search) + N'%'
                  )
            """;
        var parameters = new
        {
            Search = search,
            Offset = (page - 1) * pageSize,
            PageSize = pageSize
        };

        int totalCount = await connection.ExecuteScalarAsync<int>(
            new CommandDefinition($"SELECT COUNT(*) {fromSql};", parameters, cancellationToken: cancellationToken));

        const string dataSql =
            $"""
            SELECT
                c.Id,
                c.Title,
                c.Channel,
                c.Status,
                c.SegmentId,
                s.Name AS SegmentName,
                c.UpdatedAtUtc,
                c.BudgetLimit,
                c.BudgetSpent,
                c.CostPerMessage,
                c.MinChurnScore,
                c.MinPropensityScore,
                c.RequireInStockProductId,
                c.Hypothesis,
                c.ScheduledAtUtc,
                c.KpiName,
                c.ConversionWindowDays,
                c.ScenarioType
            {fromSql}
            ORDER BY c.UpdatedAtUtc DESC, c.Id DESC
            OFFSET @Offset ROWS FETCH NEXT @PageSize ROWS ONLY;
            """;

        List<CampaignRow> rows = (await connection.QueryAsync<CampaignRow>(
            new CommandDefinition(
                dataSql,
                parameters,
                cancellationToken: cancellationToken))).AsList();

        List<ListedCampaign> items = [.. rows.Select(Map)];
        return new PaginatedResult<ListedCampaign>(items, page, pageSize, totalCount);
    }

    private static ListedCampaign Map(CampaignRow row) =>
        new(
            row.Id,
            row.Title,
            row.Channel,
            row.Status,
            NamedOrNull(row.SegmentId, row.SegmentName),
            row.UpdatedAtUtc,
            row.BudgetLimit,
            row.BudgetSpent,
            row.CostPerMessage,
            row.MinChurnScore,
            row.MinPropensityScore,
            row.RequireInStockProductId,
            row.Hypothesis,
            row.ScheduledAtUtc,
            row.KpiName,
            row.ConversionWindowDays,
            row.ScenarioType);

    private static CampaignNamedRef? NamedOrNull(Guid? id, string? name) =>
        id is Guid value && value != Guid.Empty
            ? new CampaignNamedRef(value, name ?? string.Empty)
            : null;

    private sealed record CampaignRow(
        Guid Id,
        string Title,
        string Channel,
        string Status,
        Guid? SegmentId,
        string? SegmentName,
        DateTime UpdatedAtUtc,
        decimal? BudgetLimit,
        decimal BudgetSpent,
        decimal CostPerMessage,
        decimal? MinChurnScore,
        decimal? MinPropensityScore,
        Guid? RequireInStockProductId,
        string Hypothesis,
        DateTime? ScheduledAtUtc,
        string KpiName,
        int ConversionWindowDays,
        string ScenarioType);
}
