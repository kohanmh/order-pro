using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Pricing.PublicApi;

public interface IPricingVendorDirectoryApi
{
    Task<Result<IReadOnlyList<PricingVendorBranchName>>> LookupVendorsAsync(
        IReadOnlyCollection<Guid> vendorIds, CancellationToken cancellationToken = default) =>
        throw new NotSupportedException();

    Task<Result<IReadOnlyList<PricingActiveVendor>>> ListActiveVendorsAsync(
        CancellationToken cancellationToken = default) => throw new NotSupportedException();

    Task<IReadOnlyList<Guid>> GetActiveVendorIdsAsync(
        IReadOnlyCollection<Guid> vendorIds,
        CancellationToken cancellationToken = default) =>
        throw new NotSupportedException();

    Task<IReadOnlyList<PricingVendorBranchLookup>> LookupVendorBranchesAsync(
        IReadOnlyCollection<Guid> vendorBranchIds,
        CancellationToken cancellationToken = default) =>
        throw new NotSupportedException();

    Task<IReadOnlyList<Guid>> SearchVendorBranchIdsAsync(
        string searchTerm,
        CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<Guid>>([]);

    Task<Result<IReadOnlyList<PricingVendorProfile>>> LookupVendorProfilesAsync(
        IReadOnlyCollection<Guid> vendorIds,
        CancellationToken cancellationToken = default) =>
        Task.FromResult(Result.Success<IReadOnlyList<PricingVendorProfile>>([]));

    Task<IReadOnlyList<VendorLookup>> GetVendorsAsync(CancellationToken cancellationToken = default);
}