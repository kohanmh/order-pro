using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Inventory.Application.Abstractions.Data;
using OrderPro.Modules.Inventory.Domain;
using OrderPro.Modules.Inventory.Domain.Warehouses;

namespace OrderPro.Modules.Inventory.Application.Warehouses.Commands.ArchiveWarehouse;

internal sealed class ArchiveWarehouseCommandHandler(
    IWarehouseRepository warehouseRepository,
    IUnitOfWork unitOfWork) : ICommandHandler<ArchiveWarehouseCommand>
{
    public async Task<Result> Handle(ArchiveWarehouseCommand request, CancellationToken cancellationToken)
    {
        Warehouse? warehouse = await warehouseRepository.GetAsync(request.WarehouseId, cancellationToken);
        if (warehouse is null)
        {
            return Result.Failure(WarehouseErrors.NotFound(request.WarehouseId));
        }

        warehouse.Archive();
        return await unitOfWork.SaveAsync(
            InventoryErrors.ConcurrencyConflict,
            WarehouseErrors.CodeAlreadyExists,
            cancellationToken);
    }
}
