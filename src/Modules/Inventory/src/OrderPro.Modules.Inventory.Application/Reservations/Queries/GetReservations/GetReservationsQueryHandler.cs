using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.Modules.Catalog.PublicApi;

namespace OrderPro.Modules.Inventory.Application.Reservations.Queries.GetReservations;

internal sealed class GetReservationsQueryHandler(
    IDbConnectionFactory dbConnectionFactory,
    ICatalogApi catalog)
    : IQueryHandler<GetReservationsQuery, PaginatedResult<ReservationAdminResponse>>
{
    public async Task<Result<PaginatedResult<ReservationAdminResponse>>> Handle(
        GetReservationsQuery request,
        CancellationToken cancellationToken)
    {
        (int page, int pageSize, string term) = PagingNormalizer.Normalize(
            request.Page,
            request.PageSize,
            request.SearchTerm);

        Guid[] matchedProductIds = [];
        if (term.Length > 0)
        {
            matchedProductIds =
            [
                .. (await catalog.SearchProductIdsAsync(term, includeInactive: true, cancellationToken))
                    .Where(id => id != Guid.Empty)
                    .Distinct()
            ];
        }

        bool hasSearch = term.Length > 0;
        bool hasProductMatch = matchedProductIds.Length > 0;

        var filter = new
        {
            request.Status,
            Search = term,
            HasSearch = hasSearch ? 1 : 0,
            HasProductMatch = hasProductMatch ? 1 : 0,
            ProductIds = hasProductMatch ? matchedProductIds : [Guid.Empty]
        };

        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);

        int totalCount = await connection.ExecuteScalarAsync<int>(new CommandDefinition(
            GetReservationsSql.Count,
            filter,
            cancellationToken: cancellationToken));

        List<ReservationRow> rows = (await connection.QueryAsync<ReservationRow>(new CommandDefinition(
            GetReservationsSql.List,
            new
            {
                request.Status,
                filter.Search,
                filter.HasSearch,
                filter.HasProductMatch,
                filter.ProductIds,
                Offset = (page - 1) * pageSize,
                PageSize = pageSize
            },
            cancellationToken: cancellationToken))).AsList();

        IReadOnlyDictionary<Guid, CatalogProductLookupItem> products =
            await ReservationMapping.LoadProductsAsync(
                catalog,
                rows.Select(row => row.ProductId),
                cancellationToken);

        return new PaginatedResult<ReservationAdminResponse>(
            [.. rows.Select(row => ReservationMapping.Map(row, products))],
            page,
            pageSize,
            totalCount);
    }
}
