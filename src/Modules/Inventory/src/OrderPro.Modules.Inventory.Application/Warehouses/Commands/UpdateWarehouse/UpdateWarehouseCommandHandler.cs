using OrderPro.Modules.Inventory.Application.Abstractions.Data;
using OrderPro.Modules.Inventory.Domain.Warehouses;

namespace OrderPro.Modules.Inventory.Application.Warehouses.Commands.UpdateWarehouse;

internal sealed class UpdateWarehouseCommandHandler(
    IWarehouseCommandRepository warehouseRepository,
    IUnitOfWork unitOfWork) : ICommandHandler<UpdateWarehouseCommand>
{
    public async Task<Result> Handle(
        UpdateWarehouseCommand request,
        CancellationToken cancellationToken)
    {
        Warehouse? warehouse = await warehouseRepository.GetByIdAsync(request.WarehouseId, cancellationToken);
        if (warehouse is null)
        {
            return Result.Failure(WarehouseErrors.NotFound(request.WarehouseId));
        }

        bool occupancyLock = await warehouseRepository.HasOccupancyAsync(warehouse.Id, cancellationToken);
        Result update = warehouse.Update(
            request.Name,
            request.Code,
            request.VendorBranchId,
            request.IsActive,
            occupancyLock);
        if (update.IsFailure)
        {
            return update;
        }

        if (await warehouseRepository.IsCodeTakenAsync(warehouse.Code, warehouse.Id, cancellationToken))
        {
            return Result.Failure(WarehouseErrors.CodeAlreadyExists);
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
