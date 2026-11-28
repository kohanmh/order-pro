

namespace OrderPro.Modules.Ordering.Application.Abstractions.Pricing;

public sealed record VendorBranchLookupItem(
    Guid Id,
    string Name,
    Guid VendorId,
    string VendorName,
    bool IsActive);

public interface IVendorBranchLookupClient
{
    Task<IReadOnlyDictionary<Guid, VendorBranchLookupItem>> GetByIdsAsync(
        IReadOnlyList<Guid> vendorBranchIds,
        string accessToken,
        CancellationToken cancellationToken);
}
