using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Inventory.Application.Warehouses.Commands.ArchiveWarehouse;

public sealed record ArchiveWarehouseCommand(Guid WarehouseId) : ICommand;
