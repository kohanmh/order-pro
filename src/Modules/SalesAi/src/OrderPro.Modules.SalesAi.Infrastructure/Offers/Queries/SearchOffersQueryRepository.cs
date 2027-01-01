using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Infrastructure.Data.Queries;
using OrderPro.Modules.SalesAi.Infrastructure.Database.Queries;
using OrderPro.Modules.SalesAi.Application.Offers.Queries.SearchOffers;

namespace OrderPro.Modules.SalesAi.Infrastructure.Offers.Queries;

internal sealed class SearchOffersQueryRepository(IDapperQueryExecutor<SalesAiQueryModule> executor) : ISearchOffersQueryRepository
{
    public async Task<List<SearchOffersRow>> ReadAsync(string? search, OfferSearchCursor? cursor, int limit, CancellationToken cancellationToken)
    {
        const string sql =
            """
            SELECT
                o.Id,
                o.Pitch,
                o.OfferKind,
                o.CreatedAtUtc
            FROM [salesai].Offers AS o
            WHERE (
                    @Search IS NULL
                    OR LOWER(o.Pitch) LIKE N'%' + LOWER(@Search) + N'%'
                    OR LOWER(o.OfferKind) LIKE N'%' + LOWER(@Search) + N'%'
                  )
              AND (
                    @CreatedAtUtc IS NULL
                    OR o.CreatedAtUtc < @CreatedAtUtc
                    OR (o.CreatedAtUtc = @CreatedAtUtc AND o.Id < @Id)
                  )
            ORDER BY o.CreatedAtUtc DESC, o.Id DESC
            OFFSET 0 ROWS FETCH NEXT @Take ROWS ONLY;
            """;

        var items = (await executor.QueryAsync<SearchOffersRow>(QueryConsistency.Eventual, "SalesAi.SearchOffers.QueryAsync",
                sql,
                new
                {
                    Search = search,
                    cursor?.CreatedAtUtc,
                    cursor?.Id,
                    Take = limit + 1
                }, cancellationToken)).ToList();
        return items;
    }
}
