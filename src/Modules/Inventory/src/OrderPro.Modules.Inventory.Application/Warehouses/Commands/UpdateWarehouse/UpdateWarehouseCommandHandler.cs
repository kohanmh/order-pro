using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Inventory.Application.Abstractions.Data;
using OrderPro.Modules.Inventory.Application.Abstractions.Pricing;
using OrderPro.Modules.Inventory.Application.Warehouses.Queries.GetWarehouses;
using OrderPro.Modules.Inventory.Domain;
using OrderPro.Modules.Inventory.Domain.Warehouses;

namespace OrderPro.Modules.Inventory.Application.Warehouses.Commands.UpdateWarehouse;

internal sealed class UpdateWarehouseCommandHandler(
    IWarehouseRepository warehouseRepository,
    IVendorBranchLookupClient vendorBranches,
    IUnitOfWork unitOfWork) : ICommandHandler<UpdateWarehouseCommand, WarehouseResponse>
{
    public async Task<Result<WarehouseResponse>> Handle(
        UpdateWarehouseCommand request,
        CancellationToken cancellationToken)
    {
        Warehouse? warehouse = await warehouseRepository.GetAsync(request.WarehouseId, cancellationToken);
        if (warehouse is null)
        {
            return Result.Failure<WarehouseResponse>(WarehouseErrors.NotFound(request.WarehouseId));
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
            return Result.Failure<WarehouseResponse>(update.Error);
        }

        if (await warehouseRepository.IsCodeTakenAsync(warehouse.Code, warehouse.Id, cancellationToken))
        {
            return Result.Failure<WarehouseResponse>(WarehouseErrors.CodeAlreadyExists);
        }

        Result save = await unitOfWork.SaveAsync(
            InventoryErrors.ConcurrencyConflict,
            WarehouseErrors.CodeAlreadyExists,
            cancellationToken);

        return save.IsFailure
            ? Result.Failure<WarehouseResponse>(save.Error)
            : await WarehouseResponseComposer.ComposeAsync(warehouse, vendorBranches, cancellationToken);
    }
}
