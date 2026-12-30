using OrderPro.Modules.Inventory.Application.Abstractions.Data;
using OrderPro.Modules.Inventory.Domain.Warehouses;

namespace OrderPro.Modules.Inventory.Application.Warehouses.Commands.ArchiveWarehouse;

internal sealed class ArchiveWarehouseCommandHandler(
    IWarehouseCommandRepository warehouseRepository,
    IUnitOfWork unitOfWork) : ICommandHandler<ArchiveWarehouseCommand>
{
    public async Task<Result> Handle(ArchiveWarehouseCommand request, CancellationToken cancellationToken)
    {
        Warehouse? warehouse = await warehouseRepository.GetByIdAsync(request.WarehouseId, cancellationToken);

        if (warehouse is null)
        {
            return Result.Failure(WarehouseErrors.NotFound(request.WarehouseId));
        }

        warehouse.Archive();

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
