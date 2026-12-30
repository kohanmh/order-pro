using OrderPro.Modules.Inventory.Application.Abstractions.Data;
using OrderPro.Modules.Inventory.Domain.Lots;
using OrderPro.Modules.Inventory.Domain.Stock;

namespace OrderPro.Modules.Inventory.Application.Reservations.Commands.ReverseCommittedOrderItem;

internal sealed class ReverseCommittedOrderItemCommandHandler(
    IStockRepository stocks,
    IInventoryLotRepository lots,
    IStockReservationRepository reservations,
    IStockReservationLotAllocationRepository allocations,
    IStockMovementRepository movements,
    IDateTimeProvider clock,
    IUnitOfWork unitOfWork,
    IDistributorReservationLookup distributorReservations)
    : ICommandHandler<ReverseCommittedOrderItemCommand>
{
    public Task<Result> Handle(ReverseCommittedOrderItemCommand request, CancellationToken cancellationToken) =>
        OrderItemReservationWorkflow.ReverseAsync(
            stocks, lots, reservations, allocations, movements, clock, unitOfWork, request.OrderItemId, cancellationToken, distributorReservations);
}
