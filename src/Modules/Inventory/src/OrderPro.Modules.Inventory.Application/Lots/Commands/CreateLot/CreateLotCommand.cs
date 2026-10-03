using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.Modules.Inventory.Application.Lots.Queries.GetLots;

namespace OrderPro.Modules.Inventory.Application.Lots.Commands.CreateLot;

public sealed record CreateLotCommand(
    Guid ActorUserId,
    Guid ProductId,
    Guid WarehouseId,
    string LotNumber,
    DateOnly? ManufacturedAt,
    DateOnly? ExpiresAt,
    decimal OpeningQuantity,
    decimal UnitCost,
    string SupplierReference,
    string IdempotencyKey) : ICommand<InventoryLotResponse>;
