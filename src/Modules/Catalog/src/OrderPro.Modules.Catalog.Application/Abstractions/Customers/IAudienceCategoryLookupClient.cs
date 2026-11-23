using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Catalog.Application.Abstractions.Customers;

public sealed record AudienceCategoryLookupItem(Guid Id, string Name);

public sealed record BranchProductAvailabilityScope(
    Guid VendorBranchId,
    IReadOnlyList<Guid> ProductIds);

public interface IAudienceCategoryLookupClient
{
    Task<IReadOnlyDictionary<Guid, string>> GetCustomerNamesAsync(
        IReadOnlyCollection<Guid> ids,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyDictionary<Guid, string>> GetCustomerCategoryNamesAsync(
        IReadOnlyCollection<Guid> ids,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyDictionary<Guid, string>> GetStoreCategoryNamesAsync(
        IReadOnlyCollection<Guid> ids,
        CancellationToken cancellationToken = default);

    Task<Result<IReadOnlyList<Guid>>> GetAssignedCustomerCategoryIdsAsync(
        Guid customerId,
        CancellationToken cancellationToken = default);

    Task<Result<IReadOnlyList<Guid>>> GetAssignedStoreCategoryIdsAsync(
        Guid storeId,
        CancellationToken cancellationToken = default);

    Task<Result<bool>> IsActiveStoreForCustomerAsync(
        Guid customerId,
        Guid storeId,
        CancellationToken cancellationToken = default);

    Task<Result<bool>> HasPositiveStockAsync(
        Guid storeId,
        Guid productId,
        CancellationToken cancellationToken = default);

    Task<Result<IReadOnlyDictionary<Guid, bool>>> GetPositiveStockMapAsync(
        Guid storeId,
        IReadOnlyList<Guid> productIds,
        CancellationToken cancellationToken = default);

    Task<Result<IReadOnlyDictionary<Guid, bool>>> GetPositiveStockMapAsync(
        Guid storeId,
        IReadOnlyList<BranchProductAvailabilityScope> branchProducts,
        CancellationToken cancellationToken = default);
}
