namespace OrderPro.Modules.Customers.Application.VendorBranchAccessRequests.Queries.GetVendorBranchAccessRequests;

public sealed record VendorBranchAccessRequestItem(
    Guid Id,
    string StoreName,
    string CustomerName,
    string? VendorName,
    string? VendorCode,
    string TagCode,
    string Status,
    string RequestedAtUtc);
