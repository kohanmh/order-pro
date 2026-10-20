using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.MarketingIntel.Application.Journeys.Queries.GetJourneys;

internal sealed class GetJourneysQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<GetJourneysQuery, PaginatedResult<JourneyItemResponse>>
{
    public async Task<Result<PaginatedResult<JourneyItemResponse>>> Handle(
        GetJourneysQuery request,
        CancellationToken cancellationToken)
    {
        int page = request.Page < 1 ? 1 : request.Page;
        int pageSize = request.PageSize switch
        {
            < 1 => 10,
            > 100 => 100,
            _ => request.PageSize
        };

        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync();
        const string fromSql = "FROM [marketingintel].[Journeys] AS j";

        int totalCount = await connection.ExecuteScalarAsync<int>(
            new CommandDefinition($"SELECT COUNT(*) {fromSql};", cancellationToken: cancellationToken));

        const string dataSql =
            $"""
            SELECT
                j.Id,
                j.Name,
                j.TriggerType,
                j.IsActive
            {fromSql}
            ORDER BY j.CreatedAtUtc DESC, j.Id DESC
            OFFSET @Offset ROWS FETCH NEXT @PageSize ROWS ONLY;
            """;

        List<JourneyRow> rows = (await connection.QueryAsync<JourneyRow>(
            new CommandDefinition(
                dataSql,
                new { Offset = (page - 1) * pageSize, PageSize = pageSize },
                cancellationToken: cancellationToken))).AsList();

        List<JourneyItemResponse> items =
        [
            .. rows.Select(row => new JourneyItemResponse(
                row.Id,
                row.Name,
                JourneyTriggerLabels.ToPersian(row.TriggerType),
                row.IsActive))
        ];

        return new PaginatedResult<JourneyItemResponse>(items, page, pageSize, totalCount);
    }

    private sealed record JourneyRow(Guid Id, string Name, string TriggerType, bool IsActive);
}
