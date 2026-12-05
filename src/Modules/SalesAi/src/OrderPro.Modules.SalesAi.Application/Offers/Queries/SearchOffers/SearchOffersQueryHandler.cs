using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.SalesAi.Domain;
using OrderPro.BuildingBlocks.Application.Pagination;

namespace OrderPro.Modules.SalesAi.Application.Offers.Queries.SearchOffers;

internal sealed class SearchOffersQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<SearchOffersQuery, SearchOffersResponse>
{
    private const int DefaultLimit = 20;

    public async Task<Result<SearchOffersResponse>> Handle(
        SearchOffersQuery request,
        CancellationToken cancellationToken)
    {
        (_, int limit, string normalizedSearch) = PagingNormalizer.Normalize(1, request.Limit, request.Search, DefaultLimit);
        var cursor = OfferSearchCursor.Decode(request.Cursor);
        if (!string.IsNullOrWhiteSpace(request.Cursor) && cursor is null)
        {
            return Result.Failure<SearchOffersResponse>(SalesAiErrors.InvalidCursor);
        }

        string? search = normalizedSearch.Length == 0 ? null : normalizedSearch;
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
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

        List<Row> items = (await connection.QueryAsync<Row>(
            new CommandDefinition(
                sql,
                new
                {
                    Search = search,
                    cursor?.CreatedAtUtc,
                    cursor?.Id,
                    Take = limit + 1
                },
                cancellationToken: cancellationToken))).AsList();

        bool hasNextPage = items.Count > limit;
        if (hasNextPage)
        {
            items.RemoveAt(items.Count - 1);
        }

        string? nextCursor = hasNextPage && items.Count > 0
            ? new OfferSearchCursor(items[^1].CreatedAtUtc, items[^1].Id).Encode()
            : null;

        return new SearchOffersResponse(
            [.. items.Select(row => new SearchOfferResponse(row.Id, DisplayName(row)))],
            nextCursor,
            hasNextPage);
    }

    private static string DisplayName(Row row) =>
        string.IsNullOrWhiteSpace(row.Pitch) ? OfferLabels.KindToPersian(row.OfferKind) : row.Pitch.Trim();

    private sealed record Row(Guid Id, string Pitch, string OfferKind, DateTime CreatedAtUtc);
}
