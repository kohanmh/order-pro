using FluentValidation;

namespace OrderPro.Modules.Inventory.Application.Warehouses.Commands.ArchiveWarehouse;

internal sealed class ArchiveWarehouseCommandValidator : AbstractValidator<ArchiveWarehouseCommand>
{
    public ArchiveWarehouseCommandValidator()
    {
        RuleFor(x => x.WarehouseId).NotEmpty();
    }
}
