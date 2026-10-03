using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.Modules.Inventory.Application.Lots.Queries.GetLots;

namespace OrderPro.Modules.Inventory.Application.Lots.Commands.SetLotQuality;

public sealed record SetLotQualityCommand(
    Guid ActorUserId,
    Guid LotId,
    string Status,
    string Reason,
    string RowVersion,
    string IdempotencyKey) : ICommand<InventoryLotResponse>;
