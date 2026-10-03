using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Inventory.Application.Abstractions.Data;
using OrderPro.Modules.Inventory.Domain;
using OrderPro.Modules.Inventory.Domain.Lots;

namespace OrderPro.Modules.Inventory.Application.Lots.Commands.ReleaseReturnLot;

internal sealed class ReleaseReturnLotCommandHandler(
    IInventoryLotRepository lots,
    IDateTimeProvider clock,
    IUnitOfWork unitOfWork) : ICommandHandler<ReleaseReturnLotCommand>
{
    public async Task<Result> Handle(ReleaseReturnLotCommand request, CancellationToken cancellationToken)
    {
        InventoryLot? lot = await lots.GetAsync(request.LotId, cancellationToken);
        if (lot is null)
        {
            return Result.Failure(InventoryLotErrors.NotFound(request.LotId));
        }

        if (lot.Status != InventoryLotStatus.Quarantine)
        {
            return Result.Failure(InventoryLotErrors.NotQuarantined);
        }

        Result release = lot.SetQualityState(
            InventoryLotStatus.Active,
            "return inspection passed",
            request.ActorUserId,
            clock.UtcNow);

        if (release.IsFailure)
        {
            return release;
        }

        return await unitOfWork.SaveAsync(
            InventoryErrors.ConcurrencyConflict,
            InventoryErrors.IdempotencyConflict,
            cancellationToken);
    }
}
