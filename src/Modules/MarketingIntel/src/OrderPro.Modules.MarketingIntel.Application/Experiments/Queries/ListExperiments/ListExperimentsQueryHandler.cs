using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.MarketingIntel.Application.Experiments.Queries.ListExperiments;

internal sealed class ListExperimentsQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<ListExperimentsQuery, IReadOnlyList<ListedName>>
{
    public async Task<Result<IReadOnlyList<ListedName>>> Handle(ListExperimentsQuery request, CancellationToken cancellationToken)
    {
        (_, _, string term) = PagingNormalizer.Normalize(1, 1, request.SearchTerm);
        string? search = term.Length == 0 ? null : term;

        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
        const string sql =
            """
            SELECT
                e.Id,
                e.Name
            FROM [marketingintel].[Experiments] AS e
            WHERE (
                    @Search IS NULL
                    OR CONVERT(nvarchar(36), e.Id) LIKE N'%' + @Search + N'%'
                    OR LOWER(e.Name) LIKE N'%' + LOWER(@Search) + N'%'
                    OR LOWER(e.Status) LIKE N'%' + LOWER(@Search) + N'%'
                    OR LOWER(e.Hypothesis) LIKE N'%' + LOWER(@Search) + N'%'
                  )
            ORDER BY e.Name, e.Id;
            """;

        List<ListedName> rows = (await connection.QueryAsync<ListedName>(
            new CommandDefinition(sql, new { Search = search }, cancellationToken: cancellationToken))).AsList();
        return rows;
    }
}
