using OrderPro.Modules.Inventory.Domain.Distributor;
using OrderPro.Modules.Inventory.Application.Abstractions.Data;
using OrderPro.Modules.Inventory.Domain.Lots;
using OrderPro.Modules.Inventory.Domain.Stock;

namespace OrderPro.Modules.Inventory.Application.Reservations.Commands.CommitOrderItemReservations;

internal sealed class CommitOrderItemReservationsCommandHandler(
    IStockCommandRepository stocks,
    IInventoryLotCommandRepository lots,
    IStockReservationCommandRepository reservations,
    IStockReservationLotAllocationCommandRepository allocations,
    IDateTimeProvider clock,
    IUnitOfWork unitOfWork,
    IDistributorReservationCommandRepository distributorReservations)
    : ICommandHandler<CommitOrderItemReservationsCommand, int>
{
    public Task<Result<int>> Handle(CommitOrderItemReservationsCommand request, CancellationToken cancellationToken) =>
        OrderItemReservationWorkflow.TransitionAsync(
            stocks, lots, reservations, allocations, clock, unitOfWork, request.OrderItemId, true, cancellationToken, distributorReservations);
}
