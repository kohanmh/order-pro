using OrderPro.Modules.Inventory.Application.Abstractions.Data;
using OrderPro.Modules.Inventory.Domain.Lots;
using OrderPro.Modules.Inventory.Domain.Stock;

namespace OrderPro.Modules.Inventory.Application.Reservations.Commands.ReleaseOrderItemReservations;

internal sealed class ReleaseOrderItemReservationsCommandHandler(
    IStockRepository stocks,
    IInventoryLotRepository lots,
    IStockReservationRepository reservations,
    IStockReservationLotAllocationRepository allocations,
    IDateTimeProvider clock,
    IUnitOfWork unitOfWork,
    IDistributorReservationLookup distributorReservations)
    : ICommandHandler<ReleaseOrderItemReservationsCommand, int>
{
    public Task<Result<int>> Handle(ReleaseOrderItemReservationsCommand request, CancellationToken cancellationToken) =>
        OrderItemReservationWorkflow.TransitionAsync(
            stocks, lots, reservations, allocations, clock, unitOfWork, request.OrderItemId, false, cancellationToken, distributorReservations);
}
