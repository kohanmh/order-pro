using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Catalog.Application.Abstractions.Pricing;

public interface IVendorProductCatalogClient
{
    Task<Result<IReadOnlyList<Guid>>> GetProductIdsAsync(
        Guid vendorId,
        CancellationToken cancellationToken = default);

    Task<Result<IReadOnlyList<Guid>>> GetBranchProductIdsAsync(
        Guid vendorBranchId,
        CancellationToken cancellationToken = default);
}
