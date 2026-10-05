using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.Modules.Inventory.Application.Reservations.Queries.GetReservations;

namespace OrderPro.Modules.Inventory.Application.Reservations.Queries.GetReservation;

public sealed record GetReservationQuery(Guid ReservationId) : IQuery<ReservationAdminResponse>;