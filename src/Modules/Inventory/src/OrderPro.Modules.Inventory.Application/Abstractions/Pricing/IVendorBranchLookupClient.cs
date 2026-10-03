namespace OrderPro.Modules.Inventory.Application.Abstractions.Pricing;

public sealed record VendorBranchLookupItem(Guid Id, string Name);

public interface IVendorBranchLookupClient
{
    Task<IReadOnlyDictionary<Guid, string>> GetNamesAsync(
        IReadOnlyCollection<Guid> vendorBranchIds,
        CancellationToken cancellationToken = default);
}
