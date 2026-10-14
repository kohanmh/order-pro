namespace OrderPro.Modules.Inventory.Application.Abstractions.Pricing;

public sealed record VendorBranchLookupItem(
    Guid Id,
    string Name,
    string VendorName = "",
    Guid VendorId = default);

public interface IVendorBranchLookupClient
{
    Task<IReadOnlyDictionary<Guid, string>> GetNamesAsync(
        IReadOnlyCollection<Guid> vendorBranchIds,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<VendorBranchLookupItem>> GetAsync(
        IReadOnlyCollection<Guid> vendorBranchIds,
        CancellationToken cancellationToken = default);
}
