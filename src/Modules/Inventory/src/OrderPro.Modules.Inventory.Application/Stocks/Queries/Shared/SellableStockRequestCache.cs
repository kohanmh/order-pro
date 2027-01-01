namespace OrderPro.Modules.Inventory.Application.Stocks.Queries.Shared;

internal sealed class SellableStockRequestCache
{
    private readonly Dictionary<(Guid ProductId, Guid VendorBranchId), decimal> values = [];

    public bool TryGet(Guid productId, Guid vendorBranchId, out decimal available) =>
        values.TryGetValue((productId, vendorBranchId), out available);

    public void Set(Guid productId, Guid vendorBranchId, decimal available) =>
        values[(productId, vendorBranchId)] = available;
}
