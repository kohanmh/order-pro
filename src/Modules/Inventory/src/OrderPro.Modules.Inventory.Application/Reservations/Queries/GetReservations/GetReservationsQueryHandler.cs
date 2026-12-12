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
        (int page, int pageSize, _) = PagingNormalizer.Normalize(request.Page, request.PageSize, string.Empty);
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);

        int totalCount = await connection.ExecuteScalarAsync<int>(new CommandDefinition(
            GetReservationsSql.Count,
            new { request.Status },
            cancellationToken: cancellationToken));

        List<ReservationRow> rows = (await connection.QueryAsync<ReservationRow>(new CommandDefinition(
            GetReservationsSql.List,
            new { request.Status, Offset = (page - 1) * pageSize, PageSize = pageSize },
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
