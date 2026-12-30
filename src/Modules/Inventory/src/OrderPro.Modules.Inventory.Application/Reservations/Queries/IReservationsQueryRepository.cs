using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.Modules.Catalog.PublicApi;
using OrderPro.Modules.Inventory.Application.Reservations.Queries.GetReservation;
using OrderPro.Modules.Inventory.Application.Reservations.Queries.GetReservations;
using OrderPro.Modules.Inventory.Domain.Stock;
using OrderPro.BuildingBlocks.Application.Data;

namespace OrderPro.Modules.Inventory.Application.Reservations.Queries;

internal interface IReservationsQueryRepository : IQueryRepository
{
    Task<ReservationRow?> GetReservationAsync(Guid reservationId, CancellationToken cancellationToken);
    Task<int> GetReservationsCountAsync(string? status, string? search, int hasSearch, int hasProductMatch, IReadOnlyCollection<Guid> productIds, CancellationToken cancellationToken);
    Task<List<ReservationRow>> GetReservationsRowsAsync(string? status, string? search, int hasSearch, int hasProductMatch, IReadOnlyCollection<Guid> productIds, int offset, int pageSize, CancellationToken cancellationToken);
}
