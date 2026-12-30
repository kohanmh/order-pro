using OrderPro.Modules.Inventory.Application.Abstractions.Data;
using OrderPro.Modules.Inventory.Domain.Lots;
using OrderPro.Modules.Inventory.Domain.Stock;

namespace OrderPro.Modules.Inventory.Application.Reservations.Commands.CommitOrderItemReservations;

internal sealed class CommitOrderItemReservationsCommandHandler(
    IStockRepository stocks,
    IInventoryLotRepository lots,
    IStockReservationRepository reservations,
    IStockReservationLotAllocationRepository allocations,
    IDateTimeProvider clock,
    IUnitOfWork unitOfWork,
    IDistributorReservationLookup distributorReservations)
    : ICommandHandler<CommitOrderItemReservationsCommand, int>
{
    public Task<Result<int>> Handle(CommitOrderItemReservationsCommand request, CancellationToken cancellationToken) =>
        OrderItemReservationWorkflow.TransitionAsync(
            stocks, lots, reservations, allocations, clock, unitOfWork, request.OrderItemId, true, cancellationToken, distributorReservations);
}
