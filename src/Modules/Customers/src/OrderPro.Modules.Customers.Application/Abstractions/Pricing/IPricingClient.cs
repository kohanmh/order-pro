using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Customers.Application.Abstractions.Pricing;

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

public sealed record VendorResponse(
    Guid VendorId,
    string VendorName,
    Guid BranchId,
    string BranchName);

public sealed record VendorBranchLookup(
    Guid Id,
    string Name,
    string Code,
    Guid VendorId,
    string VendorName);

public sealed record ActiveVendorCatalogItem(
    Guid Id,
    string Name,
    string? ImagePath);