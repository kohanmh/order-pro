using OrderPro.Modules.Customers.Domain.VendorBranchAccessRequests;

namespace OrderPro.Modules.Customers.Presentation.VendorBranchAccessRequests;

internal sealed class VendorBranchAccessRequestFilters
{
    public VendorBranchAccessRequestStatus? Status { get; init; }
    public string? TagCode { get; init; }
    public string? VendorCode { get; init; }
    public string? StoreName { get; init; }
}
