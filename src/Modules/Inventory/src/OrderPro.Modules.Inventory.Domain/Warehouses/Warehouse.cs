namespace OrderPro.Modules.Inventory.Domain.Warehouses;

public sealed class Warehouse : AggregateRoot<Guid>
{
    private Warehouse()
    {
    }

    private Warehouse(Guid id, string name, string code, Guid? vendorBranchId)
        : base(id)
    {
        Name = name;
        Code = code;
        VendorBranchId = vendorBranchId;
        IsActive = true;
    }

    public string Name { get; private set; } = null!;
    public string Code { get; private set; } = null!;
    public Guid? VendorBranchId { get; private set; }
    public bool IsDistributorManaged { get; private set; }
    public bool IsActive { get; private set; } = true;

    public static Result<Warehouse> Create(string name, string code, Guid? vendorBranchId = null)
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

        return new Warehouse(
            Guid.NewGuid(),
            nameText.Value,
            codeText.Value.ToUpperInvariant(),
            NormalizeVendorBranchId(vendorBranchId));
    }

    public Result Update(string name, string code, Guid? vendorBranchId, bool isActive, bool occupancyLock = false)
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

        // PUT contract is name/code/isActive. Null branch means "leave as-is",
        // so a missing picker value does not look like a branch change.
        Guid? nextBranch = NormalizeVendorBranchId(vendorBranchId) ?? VendorBranchId;
        if (occupancyLock && nextBranch != VendorBranchId)
        {
            return Result.Failure(WarehouseErrors.BranchOwnershipLocked);
        }

        Name = nameText.Value;
        Code = codeText.Value.ToUpperInvariant();
        VendorBranchId = nextBranch;
        IsActive = isActive;
        return Result.Success();
    }

    public Result SetDistributorManaged(bool isDistributorManaged)
    {
        if (isDistributorManaged && VendorBranchId is null)
        {
            return Result.Failure(WarehouseErrors.InvalidText);
        }

        IsDistributorManaged = isDistributorManaged;
        return Result.Success();
    }

    public void Archive() => IsActive = false;

    private static Guid? NormalizeVendorBranchId(Guid? vendorBranchId) =>
        vendorBranchId is Guid id && id != Guid.Empty ? id : null;
}
