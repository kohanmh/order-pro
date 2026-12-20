using OrderPro.Modules.Customers.Application.Integrations.Pricing;

namespace OrderPro.Modules.Customers.Application.Stores.Queries;

internal sealed class StoreVendorBranchSqlRow
{
    public Guid Id { get; init; }
    public Guid StoreId { get; init; }
    public string StoreName { get; init; } = string.Empty;
    public Guid CustomerId { get; init; }
    public string CustomerName { get; init; } = string.Empty;
    public Guid VendorId { get; init; }
    public Guid VendorBranchId { get; init; }
}

internal static class StoreVendorBranchNameComposer
{
    public static async Task<IReadOnlyDictionary<Guid, VendorBranchLookup>> LoadAsync(
        IPricingClient pricingClient,
        IEnumerable<Guid> vendorBranchIds,
        CancellationToken cancellationToken)
    {
        IReadOnlyList<VendorBranchLookup> rows = await pricingClient.GetVendorBranchesAsync(
            [.. vendorBranchIds.Where(id => id != Guid.Empty).Distinct()],
            cancellationToken);

        return rows
            .Where(item => item.Id != Guid.Empty)
            .GroupBy(item => item.Id)
            .ToDictionary(group => group.Key, group => group.First());
    }

    public static (string VendorName, string VendorBranchName, string VendorBranchCode) Names(
        IReadOnlyDictionary<Guid, VendorBranchLookup> lookups,
        Guid vendorBranchId)
    {
        if (lookups.TryGetValue(vendorBranchId, out VendorBranchLookup? lookup) && lookup is not null)
        {
            return (
                lookup.VendorName ?? string.Empty,
                lookup.Name ?? string.Empty,
                lookup.Code ?? string.Empty);
        }

        return (string.Empty, string.Empty, string.Empty);
    }
}
