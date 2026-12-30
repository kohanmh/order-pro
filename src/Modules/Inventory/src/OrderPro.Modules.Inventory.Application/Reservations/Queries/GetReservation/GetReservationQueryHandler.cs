using OrderPro.Modules.Inventory.Application.Reservations.Queries;
using OrderPro.Modules.Catalog.PublicApi;
using OrderPro.Modules.Inventory.Application.Reservations.Queries.GetReservations;
using OrderPro.Modules.Inventory.Domain.Stock;

namespace OrderPro.Modules.Inventory.Application.Reservations.Queries.GetReservation;

internal sealed class GetReservationQueryHandler(
    IReservationsQueryRepository repository,
    ICatalogProductDirectoryApi catalog)
    : IQueryHandler<GetReservationQuery, ReservationAdminResponse>
{
    public async Task<Result<ReservationAdminResponse>> Handle(
        GetReservationQuery request,
        CancellationToken cancellationToken)
    {

        ReservationRow? row = await repository.GetReservationAsync(request.ReservationId, cancellationToken);

        if (row is null)
        {
            return Result.Failure<ReservationAdminResponse>(StockErrors.ReservationNotFound(request.ReservationId));
        }

        IReadOnlyDictionary<Guid, CatalogProductLookupItem> products =
            await ReservationMapping.LoadProductsAsync(catalog, [row.ProductId], cancellationToken);

        return ReservationMapping.Map(row, products);
    }
}
