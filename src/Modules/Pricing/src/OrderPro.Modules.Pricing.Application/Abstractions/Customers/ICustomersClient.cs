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

    /// <summary>
    /// Orderable branches with their owning vendor, so callers can resolve
    /// (StoreId, VendorId) -&gt; VendorBranchId without pairing independent lists.
    /// </summary>
    Task<Result<IReadOnlyList<OrderableBranch>>> GetOrderableBranchesAsync(
        Guid customerId,
        Guid storeId,
        string accessToken,
        CancellationToken cancellationToken = default);
}
