using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Infrastructure.Data.Queries;
using OrderPro.Modules.SalesAi.Infrastructure.Database.Queries;
using OrderPro.Modules.SalesAi.Application.Offers.Queries.ListOfferEvents;

namespace OrderPro.Modules.SalesAi.Infrastructure.Offers.Queries;

internal sealed class ListOfferEventsQueryRepository(IDapperQueryExecutor<SalesAiQueryModule> executor) : IListOfferEventsQueryRepository
{
    public async Task<List<ListedOfferEvent>> ReadAsync(string? search, CancellationToken cancellationToken)
    {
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

        var rows = (await executor.QueryAsync<ListedOfferEvent>(QueryConsistency.Eventual, "SalesAi.ListOfferEvents.QueryAsync", sql, new { Search = search }, cancellationToken)).ToList();
        return rows;
    }
}
