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
        (int page, int pageSize, string term) = PagingNormalizer.Normalize(request.Page, request.PageSize, request.SearchTerm);
        string? search = term.Length == 0 ? null : term;
        string[] matchedTriggers = search is null ? [] : JourneyTriggerLabels.TypesMatching(search);
        bool hasTriggerMatch = matchedTriggers.Length > 0;

        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
        const string fromSql =
            """
            FROM [marketingintel].[Journeys] AS j
            WHERE (
                    @Search IS NULL
                    OR CONVERT(nvarchar(36), j.Id) LIKE N'%' + @Search + N'%'
                    OR LOWER(j.Name) LIKE N'%' + LOWER(@Search) + N'%'
                    OR LOWER(j.TriggerType) LIKE N'%' + LOWER(@Search) + N'%'
                    OR (@HasTriggerMatch = 1 AND j.TriggerType IN @Triggers)
                  )
            """;
        var parameters = new
        {
            Search = search,
            HasTriggerMatch = hasTriggerMatch ? 1 : 0,
            Triggers = hasTriggerMatch ? matchedTriggers : [string.Empty],
            Offset = (page - 1) * pageSize,
            PageSize = pageSize
        };

        int totalCount = await connection.ExecuteScalarAsync<int>(
            new CommandDefinition($"SELECT COUNT(*) {fromSql};", parameters, cancellationToken: cancellationToken));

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
                parameters,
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
