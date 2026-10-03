using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Inventory.Application.Abstractions.Data;
using OrderPro.Modules.Inventory.Application.Abstractions.Pricing;
using OrderPro.Modules.Inventory.Application.Warehouses.Queries.GetWarehouses;
using OrderPro.Modules.Inventory.Domain;
using OrderPro.Modules.Inventory.Domain.Warehouses;

namespace OrderPro.Modules.Inventory.Application.Warehouses.Commands.CreateWarehouse;

internal sealed class CreateWarehouseCommandHandler(
    IWarehouseRepository warehouseRepository,
    IVendorBranchLookupClient vendorBranches,
    IUnitOfWork unitOfWork) : ICommandHandler<CreateWarehouseCommand, WarehouseResponse>
{
    public async Task<Result<WarehouseResponse>> Handle(
        CreateWarehouseCommand request,
        CancellationToken cancellationToken)
    {
        Result<Warehouse> create = Warehouse.Create(request.Name, request.Code, request.VendorBranchId);
        if (create.IsFailure)
        {
            return Result.Failure<WarehouseResponse>(create.Error);
        }

        Warehouse warehouse = create.Value;
        if (await warehouseRepository.IsCodeTakenAsync(warehouse.Code, null, cancellationToken))
        {
            return Result.Failure<WarehouseResponse>(WarehouseErrors.CodeAlreadyExists);
        }

        warehouseRepository.Insert(warehouse);
        Result save = await unitOfWork.SaveAsync(
            InventoryErrors.ConcurrencyConflict,
            WarehouseErrors.CodeAlreadyExists,
            cancellationToken);

        return save.IsFailure
            ? Result.Failure<WarehouseResponse>(save.Error)
            : await WarehouseResponseComposer.ComposeAsync(warehouse, vendorBranches, cancellationToken);
    }
}
