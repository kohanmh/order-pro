using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Customers.Application.Integrations.Pricing;

public interface IPricingClient
{
    Task<IReadOnlyList<VendorResponse>> GetVendorsAsync(
       IReadOnlyCollection<Guid> vendorIds,
       CancellationToken cancellationToken = default);

    Task<IReadOnlyList<VendorBranchLookup>> GetVendorBranchesAsync(
        IReadOnlyCollection<Guid> vendorBranchIds,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<ActiveVendorCatalogItem>> ListActiveVendorsAsync(
        CancellationToken cancellationToken = default);
}
