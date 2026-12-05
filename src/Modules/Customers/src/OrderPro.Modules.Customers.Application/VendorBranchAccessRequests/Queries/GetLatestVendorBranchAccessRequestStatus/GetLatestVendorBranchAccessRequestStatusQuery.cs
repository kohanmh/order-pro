using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.Modules.Customers.Domain.VendorBranchAccessRequests;

namespace OrderPro.Modules.Customers.Application.VendorBranchAccessRequests.Queries.GetLatestVendorBranchAccessRequestStatus;

public sealed record GetLatestVendorBranchAccessRequestStatusQuery(Guid StoreId, Guid CustomerId, Guid VendorId)
    : IQuery<VendorBranchAccessRequestStatus?>;
