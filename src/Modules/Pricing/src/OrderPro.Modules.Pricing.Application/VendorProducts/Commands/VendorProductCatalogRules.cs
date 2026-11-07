using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Pricing.Application.Abstractions.Catalog;
using OrderPro.Modules.Pricing.Domain.VendorProducts;

namespace OrderPro.Modules.Pricing.Application.VendorProducts.Commands;

internal static class VendorProductCatalogRules
{
    public static async Task<Result> EnsureOrderQuantityAsync(
        ICatalogClient catalogClient,
        Guid productId,
        int? minimumQuantity,
        CancellationToken cancellationToken)
    {
        IReadOnlyList<ProductLookupDto> products =
            await catalogClient.GetProductsAsync([productId], cancellationToken: cancellationToken);

        ProductLookupDto? product = products.FirstOrDefault(x => x.Id == productId);
        if (product is null)
        {
            return Result.Failure(VendorProductErrors.CatalogProductNotFound(productId));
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
