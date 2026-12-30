using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.Modules.Catalog.PublicApi;
using OrderPro.Modules.Inventory.Application.Reservations.Queries.GetReservation;
using OrderPro.Modules.Inventory.Application.Reservations.Queries.GetReservations;
using OrderPro.Modules.Inventory.Domain.Stock;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Infrastructure.Data.Queries;
using OrderPro.Modules.Inventory.Application.Reservations.Queries;
using OrderPro.Modules.Inventory.Infrastructure.Stocks.Queries;

namespace OrderPro.Modules.Inventory.Infrastructure.Reservations.Queries;

internal sealed class ReservationsQueryRepository(IDapperQueryExecutor<InventoryQueryModule> executor) : IReservationsQueryRepository
{
    public Task<ReservationRow?> GetReservationAsync(Guid reservationId, CancellationToken cancellationToken)
    {
        return executor.QuerySingleOrDefaultAsync<ReservationRow>(QueryConsistency.Strong, "inventory.GetReservation", GetReservationSql.ById, new { ReservationId = reservationId }, cancellationToken);
    }

    public Task<int> GetReservationsCountAsync(string? status, string? search, int hasSearch, int hasProductMatch, IReadOnlyCollection<Guid> productIds, CancellationToken cancellationToken)
    {
        return executor.ExecuteScalarAsync<int>(QueryConsistency.Strong, "inventory.GetReservationsCount", GetReservationsSql.Count, new { Status = status, Search = search, HasSearch = hasSearch, HasProductMatch = hasProductMatch, ProductIds = productIds }, cancellationToken);
    }

    public async Task<List<ReservationRow>> GetReservationsRowsAsync(string? status, string? search, int hasSearch, int hasProductMatch, IReadOnlyCollection<Guid> productIds, int offset, int pageSize, CancellationToken cancellationToken)
    {
        return (await executor.QueryAsync<ReservationRow>(QueryConsistency.Strong, "inventory.GetReservationsRows", GetReservationsSql.List, new { Status = status, Search = search, HasSearch = hasSearch, HasProductMatch = hasProductMatch, ProductIds = productIds, Offset = offset, PageSize = pageSize }, cancellationToken)).ToList();
    }
}
