using OrderPro.Modules.Ordering.Domain.Carts.CartItems;

namespace OrderPro.Modules.Ordering.Domain.Carts;

public sealed class ReorderCartIndex
{
    private readonly Dictionary<Guid, CartItem> _byVendorProduct;
    private readonly Dictionary<(Guid ProductId, Guid? VendorBranchId), CartItem> _byOffer;

    public ReorderCartIndex(IEnumerable<CartItem> items)
    {
        ArgumentNullException.ThrowIfNull(items);
        CartItem[] snapshot = items.ToArray();
        _byVendorProduct = snapshot.ToDictionary(x => x.VendorProductId);
        _byOffer = snapshot.ToDictionary(x => (x.ProductId, x.VendorBranchId));
    }

    public int Count => _byOffer.Count;

    public CartItem? FindHistoricalOffer(Guid vendorProductId) =>
        _byVendorProduct.GetValueOrDefault(vendorProductId);

    public CartItem? FindCurrentOffer(Guid productId, Guid? vendorBranchId) =>
        _byOffer.GetValueOrDefault((productId, vendorBranchId));

    public void Track(CartItem item)
    {
        ArgumentNullException.ThrowIfNull(item);
        _byVendorProduct[item.VendorProductId] = item;
        _byOffer[(item.ProductId, item.VendorBranchId)] = item;
    }
}
