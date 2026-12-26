using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.MarketingIntel.Application.Webhooks.Queries.ListWebhooks;

internal sealed class ListWebhooksQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<ListWebhooksQuery, IReadOnlyList<ListedWebhook>>
{
    public async Task<Result<IReadOnlyList<ListedWebhook>>> Handle(ListWebhooksQuery request, CancellationToken cancellationToken)
    {
        (_, _, string term) = PagingNormalizer.Normalize(1, 1, request.SearchTerm);
        string? search = term.Length == 0 ? null : term;

        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
        const string sql =
            """
            SELECT
                w.Id,
                w.Name,
                w.Url AS Destination,
                w.IsActive
            FROM [marketingintel].[OutboundWebhooks] AS w
            WHERE (
                    @Search IS NULL
                    OR CONVERT(nvarchar(36), w.Id) LIKE N'%' + @Search + N'%'
                    OR LOWER(w.Name) LIKE N'%' + LOWER(@Search) + N'%'
                    OR LOWER(w.Url) LIKE N'%' + LOWER(@Search) + N'%'
                  )
            ORDER BY w.Name, w.Id;
            """;

        List<ListedWebhook> rows = (await connection.QueryAsync<ListedWebhook>(
            new CommandDefinition(sql, new { Search = search }, cancellationToken: cancellationToken))).AsList();
        return rows;
    }
}
