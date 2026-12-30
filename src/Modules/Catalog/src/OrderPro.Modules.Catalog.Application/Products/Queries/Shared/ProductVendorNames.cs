using OrderPro.Modules.Pricing.PublicApi;

namespace OrderPro.Modules.Catalog.Application.Products.Queries.Shared;

internal static class ProductVendorNames
{
    internal static async Task<Result<IReadOnlyDictionary<Guid, string>>> LoadAsync(
        IPricingVendorDirectoryApi pricingApi, IEnumerable<Guid?> vendorIds, CancellationToken cancellationToken)
    {
        Guid[] ids = [.. vendorIds.OfType<Guid>().Where(id => id != Guid.Empty).Distinct()];
        if (ids.Length == 0)
        {
            return Result.Success<IReadOnlyDictionary<Guid, string>>(new Dictionary<Guid, string>());
        }

        Result<IReadOnlyList<PricingVendorProfile>> profiles =
            await pricingApi.LookupVendorProfilesAsync(ids, cancellationToken);
        return profiles.IsFailure
            ? Result.Failure<IReadOnlyDictionary<Guid, string>>(profiles.Error)
            : Result.Success<IReadOnlyDictionary<Guid, string>>(
                profiles.Value.ToDictionary(profile => profile.Id, profile => profile.Name));
    }

    internal static string Find(IReadOnlyDictionary<Guid, string> names, Guid? id) =>
        id is Guid vendorId ? names.GetValueOrDefault(vendorId) ?? string.Empty : string.Empty;
}
