namespace OrderPro.Modules.Inventory.PublicApi;

public sealed record InventoryBranchProductScope(
    Guid VendorBranchId,
    IReadOnlyList<Guid> ProductIds)
{
    public IReadOnlyDictionary<Guid, int>? MinimumQuantities { get; init; }
}
