using OrderPro.Modules.Customers.Application.VendorBranchAccessRequests.Queries.GetVendorBranchAccessRequests;

namespace OrderPro.Modules.Customers.Application.VendorBranchAccessRequests.Queries;

internal interface IVendorBranchAccessRequestsQueryRepository : IQueryRepository
{
    Task<int?> GetLatestVendorBranchAccessRequestStatusAsync(
        Guid customerId,
        Guid storeId,
        Guid vendorId,
        CancellationToken cancellationToken);

    Task<(int TotalCount, IReadOnlyList<VendorBranchAccessRequestRow> Items)> GetVendorBranchAccessRequestsAsync(
        int? status,
        string? tagCode,
        string storeName,
        string? vendorIds,
        bool useContains,
        bool paginated,
        int page,
        int pageSize,
        CancellationToken cancellationToken);
}
