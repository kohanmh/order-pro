using OrderPro.Modules.Inventory.Application.Abstractions.Data;
using OrderPro.Modules.Inventory.Domain.Warehouses;

namespace OrderPro.Modules.Inventory.Application.Warehouses.Commands.CreateWarehouse;

internal sealed class CreateWarehouseCommandHandler(
    IWarehouseCommandRepository warehouseRepository,
    IUnitOfWork unitOfWork) : ICommandHandler<CreateWarehouseCommand, Guid>
{
    public async Task<Result<Guid>> Handle(CreateWarehouseCommand request, CancellationToken cancellationToken)
    {
        Result<Warehouse> create = Warehouse.Create(request.Name, request.Code, request.VendorBranchId);
        if (create.IsFailure)
        {
            return Result.Failure<Guid>(create.Error);
        }

        Warehouse warehouse = create.Value;

        if (await warehouseRepository.IsCodeTakenAsync(warehouse.Code, null, cancellationToken))
        {
            return Result.Failure<Guid>(WarehouseErrors.CodeAlreadyExists);
        }

        warehouseRepository.Add(warehouse);

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return warehouse.Id;
    }
}
