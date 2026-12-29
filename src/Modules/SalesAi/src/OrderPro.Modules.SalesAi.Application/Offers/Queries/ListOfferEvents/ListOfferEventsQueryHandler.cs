using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.SalesAi.Application.Offers.Queries.ListOfferEvents;

internal sealed class ListOfferEventsQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<ListOfferEventsQuery, IReadOnlyList<ListedOfferEvent>>
{
    public async Task<Result<IReadOnlyList<ListedOfferEvent>>> Handle(
        ListOfferEventsQuery request,
        CancellationToken cancellationToken)
    {
        (_, _, string term) = PagingNormalizer.Normalize(1, 1, request.SearchTerm);
        string? search = term.Length == 0 ? null : term;

        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
        const string sql =
            """
            SELECT TOP (200)
                e.Id,
                e.OfferId,
                e.Kind,
                e.OccurredAtUtc
            FROM [salesai].OfferEvents AS e
            WHERE (
                    @Search IS NULL
                    OR CONVERT(nvarchar(36), e.Id) LIKE N'%' + @Search + N'%'
                    OR CONVERT(nvarchar(36), e.OfferId) LIKE N'%' + @Search + N'%'
                    OR LOWER(e.Kind) LIKE N'%' + LOWER(@Search) + N'%'
                  )
            ORDER BY e.OccurredAtUtc DESC, e.Id DESC;
            """;

        List<ListedOfferEvent> rows = (await connection.QueryAsync<ListedOfferEvent>(
            new CommandDefinition(sql, new { Search = search }, cancellationToken: cancellationToken))).AsList();
        return rows;
    }
}
