using OrderPro.Modules.Inventory.Domain.Distributor;
using OrderPro.Modules.Inventory.Application.Abstractions.Data;
using OrderPro.Modules.Inventory.Domain.Lots;
using OrderPro.Modules.Inventory.Domain.Stock;

namespace OrderPro.Modules.Inventory.Application.Reservations.Commands.ReleaseOrderItemReservations;

internal sealed class ReleaseOrderItemReservationsCommandHandler(
    IStockCommandRepository stocks,
    IInventoryLotCommandRepository lots,
    IStockReservationCommandRepository reservations,
    IStockReservationLotAllocationCommandRepository allocations,
    IDateTimeProvider clock,
    IUnitOfWork unitOfWork,
    IDistributorReservationCommandRepository distributorReservations)
    : ICommandHandler<ReleaseOrderItemReservationsCommand, int>
{
    public Task<Result<int>> Handle(ReleaseOrderItemReservationsCommand request, CancellationToken cancellationToken) =>
        OrderItemReservationWorkflow.TransitionAsync(
            stocks, lots, reservations, allocations, clock, unitOfWork, request.OrderItemId, false, cancellationToken, distributorReservations);
}
