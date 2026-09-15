using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Pricing.Application.Abstractions.Customers;

public interface ICustomersClient
{
    Task<Result> EnsurePricingScopeAsync(
        Guid? customerId,
        Guid? storeId,
        string accessToken,
        CancellationToken cancellationToken = default);

    Task<Result<IReadOnlyList<Guid>>> GetOrderableVendorBranchIdsAsync(
        Guid customerId,
        Guid storeId,
        string accessToken,
        CancellationToken cancellationToken = default);
}
