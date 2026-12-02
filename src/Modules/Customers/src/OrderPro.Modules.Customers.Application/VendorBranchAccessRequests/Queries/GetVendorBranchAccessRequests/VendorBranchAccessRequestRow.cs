using OrderPro.Modules.Customers.Domain.VendorBranchAccessRequests;

namespace OrderPro.Modules.Customers.Application.VendorBranchAccessRequests.Queries.GetVendorBranchAccessRequests;

internal sealed record VendorBranchAccessRequestRow(
    Guid Id,
    string StoreName,
    string CustomerName,
    Guid VendorId,
    string TagCode,
    VendorBranchAccessRequestStatus Status,
    DateTime RequestedAtUtc);
