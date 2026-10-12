using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Inventory.Application.Lots.Commands.ReleaseReturnLot;

public sealed record ReleaseReturnLotCommand(
    Guid ActorUserId,
    Guid LotId,
    string InspectionReference,
    string InspectionOutcome,
    string RowVersion,
    string IdempotencyKey) : ICommand;
