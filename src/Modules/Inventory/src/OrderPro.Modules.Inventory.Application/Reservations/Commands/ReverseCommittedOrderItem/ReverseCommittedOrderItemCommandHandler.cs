using OrderPro.Modules.Inventory.Domain.Distributor;
using OrderPro.Modules.Inventory.Application.Abstractions.Data;
using OrderPro.Modules.Inventory.Domain.Lots;
using OrderPro.Modules.Inventory.Domain.Stock;

namespace OrderPro.Modules.Inventory.Application.Reservations.Commands.ReverseCommittedOrderItem;

internal sealed class ReverseCommittedOrderItemCommandHandler(
    IStockCommandRepository stocks,
    IInventoryLotCommandRepository lots,
    IStockReservationCommandRepository reservations,
    IStockReservationLotAllocationCommandRepository allocations,
    IStockMovementCommandRepository movements,
    IDateTimeProvider clock,
    IUnitOfWork unitOfWork,
    IDistributorReservationCommandRepository distributorReservations)
    : ICommandHandler<ReverseCommittedOrderItemCommand>
{
    public Task<Result> Handle(ReverseCommittedOrderItemCommand request, CancellationToken cancellationToken) =>
        OrderItemReservationWorkflow.ReverseAsync(
            stocks, lots, reservations, allocations, movements, clock, unitOfWork, request.OrderItemId, cancellationToken, distributorReservations);
}
