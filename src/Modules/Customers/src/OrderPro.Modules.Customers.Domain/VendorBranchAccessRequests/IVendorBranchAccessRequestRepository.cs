namespace OrderPro.Modules.Customers.Domain.VendorBranchAccessRequests;

public interface IVendorBranchAccessRequestRepository
{
    Task<Result<Guid>> CreateIfEligibleAsync(
        VendorBranchAccessRequest request,
        CancellationToken cancellationToken);
}
