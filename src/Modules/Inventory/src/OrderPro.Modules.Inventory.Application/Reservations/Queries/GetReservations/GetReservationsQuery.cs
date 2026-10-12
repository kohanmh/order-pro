using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;

namespace OrderPro.Modules.Inventory.Application.Reservations.Queries.GetReservations;

public sealed record GetReservationsQuery(
    int Page,
    int PageSize,
    string? Status) : IQuery<PaginatedResult<ReservationAdminResponse>>;
