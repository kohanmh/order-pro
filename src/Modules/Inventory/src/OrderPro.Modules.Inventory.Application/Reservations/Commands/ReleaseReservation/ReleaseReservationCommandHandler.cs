using OrderPro.Modules.Inventory.Application.Abstractions.Data;
using OrderPro.Modules.Inventory.Application.Stocks;
using OrderPro.Modules.Inventory.Domain.Lots;
using OrderPro.Modules.Inventory.Domain.Stock;

namespace OrderPro.Modules.Inventory.Application.Reservations.Commands.ReleaseReservation;

internal sealed class ReleaseReservationCommandHandler(
    IStockCommandRepository stocks,
    IInventoryLotCommandRepository lots,
    IStockReservationCommandRepository reservations,
    IStockReservationLotAllocationCommandRepository allocations,
    IStockMovementCommandRepository movements,
    IDateTimeProvider clock,
    IUnitOfWork unitOfWork)
    : ICommandHandler<ReleaseReservationCommand, InventoryOperationResponse>
{
    public Task<Result<InventoryOperationResponse>> Handle(
        ReleaseReservationCommand request,
        CancellationToken cancellationToken) =>
        ReservationTransition.ExecuteAsync(
            stocks, lots, reservations, allocations, movements, clock, unitOfWork,
            request.ReservationId, request.IdempotencyKey, request.CorrelationId, "release", false, cancellationToken);
}
