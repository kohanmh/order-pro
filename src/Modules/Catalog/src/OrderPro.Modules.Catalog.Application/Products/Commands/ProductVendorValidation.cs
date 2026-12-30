using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Catalog.Domain.Products;
using OrderPro.Modules.Pricing.PublicApi;

namespace OrderPro.Modules.Catalog.Application.Products.Commands;

internal static class ProductVendorValidation
{
    public static async Task<Result> EnsureActiveOwnerAsync(
        Product product,
        IPricingQueryApi pricingApi,
        CancellationToken cancellationToken)
    {
        IReadOnlyList<PricingProductVendorOwner> owners =
            await pricingApi.GetActiveVendorOwnersAsync([product.Id], cancellationToken);
        Guid[] offerVendors = [.. owners.Select(owner => owner.VendorId).Distinct()];
        IReadOnlyList<Guid> activeVendors = await pricingApi.GetActiveVendorIdsAsync(
            product.VendorID is Guid current ? [current] : offerVendors,
            cancellationToken);
        Result<Guid> vendorId = Resolve(
            product.VendorID, null, offerVendors, activeVendors.ToHashSet());
        return vendorId.IsFailure
            ? Result.Failure(vendorId.Error)
            : product.AssignVendorIfMissing(vendorId.Value);
    }

    public static Result<Guid> Resolve(
        Guid? currentVendorId,
        Guid? requestedVendorId,
        IReadOnlyCollection<Guid> offerVendorIds,
        IReadOnlySet<Guid> activeVendorIds)
    {
        if (currentVendorId is Guid current && requestedVendorId is Guid requested
            && current != requested)
        {
            return Result.Failure<Guid>(ProductErrors.VendorChangeNotAllowed);
        }

        Guid[] offers = [.. offerVendorIds.Where(id => id != Guid.Empty).Distinct()];
        Guid? vendorId = requestedVendorId ?? currentVendorId;
        if (vendorId is null && offers.Length == 1)
        {
            vendorId = offers[0];
        }

        if (vendorId is null || vendorId == Guid.Empty)
        {
            return Result.Failure<Guid>(ProductErrors.VendorRequired);
        }

        if (offers.Any(id => id != vendorId))
        {
            return Result.Failure<Guid>(ProductErrors.VendorChangeNotAllowed);
        }

        if (!activeVendorIds.Contains(vendorId.Value))
        {
            return Result.Failure<Guid>(ProductErrors.VendorUnavailable);
        }

        return vendorId.Value;
    }
}
