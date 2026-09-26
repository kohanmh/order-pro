using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Customers.Application.Abstractions.Pricing;

public interface IPricingClient
{
    Task<IReadOnlyList<VendorResponse>> GetVendorsAsync(
       IReadOnlyCollection<Guid> vendorIds,
       CancellationToken cancellationToken = default);
}

public sealed record VendorResponse(
    Guid Id,
    string Name,
    Guid VendorBranchId,
    string Branch);