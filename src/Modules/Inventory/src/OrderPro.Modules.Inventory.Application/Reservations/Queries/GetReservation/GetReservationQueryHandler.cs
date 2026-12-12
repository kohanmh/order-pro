using OrderPro.Modules.Catalog.PublicApi;
using OrderPro.Modules.Inventory.Application.Reservations.Queries.GetReservations;
using OrderPro.Modules.Inventory.Domain.Stock;

namespace OrderPro.Modules.Inventory.Application.Reservations.Queries.GetReservation;

internal sealed class GetReservationQueryHandler(
    IDbConnectionFactory dbConnectionFactory,
    ICatalogApi catalog)
    : IQueryHandler<GetReservationQuery, ReservationAdminResponse>
{
    public async Task<Result<ReservationAdminResponse>> Handle(
        GetReservationQuery request,
        CancellationToken cancellationToken)
    {
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);

        ReservationRow? row = await connection.QuerySingleOrDefaultAsync<ReservationRow>(new CommandDefinition(
            GetReservationSql.ById,
            new { request.ReservationId },
            cancellationToken: cancellationToken));

        if (row is null)
        {
            return Result.Failure<ReservationAdminResponse>(StockErrors.ReservationNotFound(request.ReservationId));
        }

        IReadOnlyDictionary<Guid, CatalogProductLookupItem> products =
            await ReservationMapping.LoadProductsAsync(catalog, [row.ProductId], cancellationToken);

        return ReservationMapping.Map(row, products);
    }
}
