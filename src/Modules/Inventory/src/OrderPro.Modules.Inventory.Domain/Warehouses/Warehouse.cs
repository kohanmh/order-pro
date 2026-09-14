using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Inventory.Domain.Warehouses;

public static class WarehouseErrors
{
    public static Error NotFound(Guid warehouseId) =>
        Error.NotFound("Warehouses.NotFound", $"The warehouse with the identifier {warehouseId} was not found");

    public static readonly Error InvalidText =
        Error.Problem("Warehouses.InvalidText", "Warehouse text is invalid");

    public static readonly Error CodeAlreadyExists =
        Error.Conflict("Warehouses.CodeAlreadyExists", "Warehouse code already exists");
}

public sealed class Warehouse : Entity
{
    private Warehouse()
    {
    }

    public Guid Id { get; private set; }
    public string Name { get; private set; } = null!;
    public string Code { get; private set; } = null!;
    public bool IsActive { get; private set; } = true;

    public static Result<Warehouse> Create(string name, string code)
    {
        Result<string> nameText = InventoryText.Required(name, 120, WarehouseErrors.InvalidText);
        if (nameText.IsFailure)
        {
            return Result.Failure<Warehouse>(nameText.Error);
        }

        Result<string> codeText = InventoryText.Required(code, 32, WarehouseErrors.InvalidText);
        if (codeText.IsFailure)
        {
            return Result.Failure<Warehouse>(codeText.Error);
        }

        return new Warehouse
        {
            Id = Guid.NewGuid(),
            Name = nameText.Value,
            Code = codeText.Value.ToUpperInvariant(),
            IsActive = true
        };
    }

    public Result Update(string name, string code)
    {
        Result<string> nameText = InventoryText.Required(name, 120, WarehouseErrors.InvalidText);
        if (nameText.IsFailure)
        {
            return nameText;
        }

        Result<string> codeText = InventoryText.Required(code, 32, WarehouseErrors.InvalidText);
        if (codeText.IsFailure)
        {
            return codeText;
        }

        Name = nameText.Value;
        Code = codeText.Value.ToUpperInvariant();
        return Result.Success();
    }

    public void Archive() => IsActive = false;
}
