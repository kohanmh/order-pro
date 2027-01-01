using OrderPro.Modules.Customers.Application.Stores.Queries.GetStoreVendorBranches;
using OrderPro.Modules.Customers.Application.Stores.Queries.GetStoreVendors;

namespace OrderPro.Modules.Customers.Application.Stores.Queries.Vendors;

internal interface IStoreVendorQueryRepository : IQueryRepository
{
    Task<IReadOnlyList<Guid>> GetAssignedVendorIdsForStoreAsync(Guid storeId, CancellationToken cancellationToken);

    Task<IReadOnlyList<Guid>> GetStoreVendorBranchIdsAsync(Guid storeId, CancellationToken cancellationToken);

    Task<bool> IsVendorAssignedToStoreAsync(Guid storeId, Guid vendorId, CancellationToken cancellationToken);

    Task<bool> StoreExistsAsync(Guid storeId, CancellationToken cancellationToken);

    Task<IReadOnlyList<StoreVendorBranchRow>> GetStoreVendorBranchesAsync(Guid storeId, CancellationToken cancellationToken);

    Task<IReadOnlyList<Guid>> GetActiveStoreVendorIdsAsync(Guid storeId, CancellationToken cancellationToken);

    Task<(int TotalCount, IReadOnlyList<StoreVendorListRow> Items)> GetStoreVendorPageAsync(
        Guid? storeId,
        Guid? vendorId,
        string? search,
        int page,
        int pageSize,
        CancellationToken cancellationToken);

    Task<(int TotalCount, IReadOnlyList<StoreVendorBranchRow> Items)> GetAdminStoreVendorBranchPageAsync(
        Guid? storeId,
        Guid? vendorId,
        string? search, Guid[] matchedBranchIds, Guid[] matchedVendorIds,
        int page,
        int pageSize,
        CancellationToken cancellationToken);
    Task<IReadOnlyList<StoreBranchStatusRow>> GetStoreBranchStatusRowsAsync(Guid storeId, CancellationToken cancellationToken);
    Task<IReadOnlyList<BranchCustomerStatus>> GetBranchCustomerStatusesAsync(int[] companies, string[] nationalCodes, string tagCode, string postalCode, CancellationToken cancellationToken);
}
