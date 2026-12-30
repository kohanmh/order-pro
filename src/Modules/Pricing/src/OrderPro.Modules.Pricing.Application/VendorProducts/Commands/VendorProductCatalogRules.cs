using OrderPro.Modules.Pricing.Domain.VendorProducts;
using OrderPro.Modules.Catalog.PublicApi;

namespace OrderPro.Modules.Pricing.Application.VendorProducts.Commands;

internal static class VendorProductCatalogRules
{
    public static async Task<Result> EnsureOrderQuantityAsync(
        ICatalogProductDirectoryApi catalogClient,
        Guid productId,
        Guid vendorId,
        int? minimumQuantity,
        CancellationToken cancellationToken)
    {
        IReadOnlyList<CatalogProductLookupItem> products =
            await catalogClient.LookupProductsAsync([productId], cancellationToken);

        CatalogProductLookupItem? product = products.FirstOrDefault(x => x.Id == productId);
        if (product is null)
        {
            return Result.Failure(VendorProductErrors.CatalogProductNotFound(productId));
        }

        Result owner = VendorProductOwnership.Ensure(product.VendorId, vendorId);
        if (owner.IsFailure)
        {
            return owner;
        }

        Result<VendorProduct> probe = VendorProduct.Create(
            Guid.NewGuid(),
            Guid.NewGuid(),
            productId,
            null,
            minimumQuantity,
            isActive: true,
            DateTime.UnixEpoch);

        if (probe.IsFailure)
        {
            return Result.Failure(probe.Error);
        }

        Result<int> firstValid = probe.Value.FirstValidOrderQuantity(
            product.MinOrderQuantity,
            product.MaxOrderQuantity,
            product.PackSize);

        return firstValid.IsFailure
            ? Result.Failure(firstValid.Error)
            : Result.Success();
    }
}
