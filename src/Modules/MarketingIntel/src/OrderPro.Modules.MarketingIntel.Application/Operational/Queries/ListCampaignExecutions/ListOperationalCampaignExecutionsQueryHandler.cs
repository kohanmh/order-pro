using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.MarketingIntel.Application.Operational.Queries.ListCampaignExecutions;

internal sealed class ListOperationalCampaignExecutionsQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<ListOperationalCampaignExecutionsQuery, IReadOnlyList<OperationalRecord>>
{
    public async Task<Result<IReadOnlyList<OperationalRecord>>> Handle(
        ListOperationalCampaignExecutionsQuery request,
        CancellationToken cancellationToken)
    {
        (_, _, string term) = PagingNormalizer.Normalize(1, 1, request.SearchTerm);
        string? search = term.Length == 0 ? null : term;

        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
        const string sql =
            """
            SELECT TOP (200)
                e.Id,
                e.Status,
                e.SkipReason,
                e.UpdatedAtUtc
            FROM [marketingintel].[CampaignExecutions] AS e
            WHERE (
                    @Search IS NULL
                    OR CONVERT(nvarchar(36), e.Id) LIKE N'%' + @Search + N'%'
                    OR LOWER(e.Status) LIKE N'%' + LOWER(@Search) + N'%'
                    OR LOWER(e.SkipReason) LIKE N'%' + LOWER(@Search) + N'%'
                    OR CONVERT(nvarchar(36), e.CampaignId) LIKE N'%' + @Search + N'%'
                    OR CONVERT(nvarchar(36), e.UserId) LIKE N'%' + @Search + N'%'
                  )
            ORDER BY e.UpdatedAtUtc DESC, e.Id DESC;
            """;

        List<ExecutionRow> rows = (await connection.QueryAsync<ExecutionRow>(
            new CommandDefinition(sql, new { Search = search }, cancellationToken: cancellationToken))).AsList();

        return rows
            .Select(item => new OperationalRecord(
                item.Id,
                "campaign-executions",
                string.IsNullOrWhiteSpace(item.SkipReason) ? item.Status : $"{item.Status}:{item.SkipReason}",
                item.UpdatedAtUtc))
            .ToArray();
    }

    private sealed record ExecutionRow(Guid Id, string Status, string SkipReason, DateTime UpdatedAtUtc);
}
