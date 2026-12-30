using OrderPro.Modules.Inventory.Application.Reservations.Queries;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.Modules.Catalog.PublicApi;

namespace OrderPro.Modules.Inventory.Application.Reservations.Queries.GetReservations;

internal sealed class GetReservationsQueryHandler(
    IReservationsQueryRepository repository,
    ICatalogProductDirectoryApi catalog)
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

        int totalCount = await repository.GetReservationsCountAsync(filter.Status, filter.Search, filter.HasSearch, filter.HasProductMatch, filter.ProductIds, cancellationToken);

        List<ReservationRow> rows = await repository.GetReservationsRowsAsync(request.Status, filter.Search, filter.HasSearch, filter.HasProductMatch, filter.ProductIds, (page - 1) * pageSize, pageSize, cancellationToken);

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
