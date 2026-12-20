using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.Modules.Customers.Application.Stores.Queries;
using OrderPro.Modules.Customers.Application.Stores.Queries.GetAdminStoreVendorBranches;
using OrderPro.Modules.Customers.Application.Stores.Queries.GetAssignedVendorIdsForStore;
using OrderPro.Modules.Customers.Application.Stores.Queries.GetStoreVendorBranchIds;
using OrderPro.Modules.Customers.Application.Stores.Queries.GetStoreVendorBranches;
using OrderPro.Modules.Customers.Application.Stores.Queries.GetStoreVendors;
using OrderPro.Modules.Customers.Application.Stores.Queries.GetStoreVendorsWithActivation;
using OrderPro.Modules.Customers.Application.Stores.Queries.IsVendorAssignedToStore;
using OrderPro.Modules.Customers.Domain.Stores;

namespace OrderPro.Modules.Customers.Application.Stores.Queries.Vendors;

internal interface IStoreVendorQueryRepository : IQueryRepository
{
    Task<IReadOnlyList<Guid>> GetAssignedVendorIdsForStoreAsync(Guid storeId, CancellationToken cancellationToken);

    Task<IReadOnlyList<Guid>> GetStoreVendorBranchIdsAsync(Guid storeId, CancellationToken cancellationToken);

    Task<bool> IsVendorAssignedToStoreAsync(Guid storeId, Guid vendorId, CancellationToken cancellationToken);

    Task<bool> StoreExistsAsync(Guid storeId, CancellationToken cancellationToken);

    Task<IReadOnlyList<StoreVendorBranchSqlRow>> GetStoreVendorBranchesAsync(Guid storeId, CancellationToken cancellationToken);

    Task<IReadOnlyList<Guid>> GetActiveStoreVendorIdsAsync(Guid storeId, CancellationToken cancellationToken);

    Task<(int TotalCount, IReadOnlyList<StoreVendorListRow> Items)> GetStoreVendorPageAsync(
        Guid? storeId,
        Guid? vendorId,
        string? search,
        int page,
        int pageSize,
        CancellationToken cancellationToken);

    Task<(int TotalCount, IReadOnlyList<StoreVendorBranchSqlRow> Items)> GetAdminStoreVendorBranchPageAsync(
        Guid? storeId,
        Guid? vendorId,
        string? search,
        int page,
        int pageSize,
        CancellationToken cancellationToken);
}
