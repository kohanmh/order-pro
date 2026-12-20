using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Domain.ValueObjects;
using OrderPro.Modules.Customers.Application.VendorBranchAccessRequests.Queries.GetLatestVendorBranchAccessRequestStatus;
using OrderPro.Modules.Customers.Application.VendorBranchAccessRequests.Queries.GetVendorBranchAccessRequests;
using OrderPro.Modules.Customers.Domain.VendorBranchAccessRequests;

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
