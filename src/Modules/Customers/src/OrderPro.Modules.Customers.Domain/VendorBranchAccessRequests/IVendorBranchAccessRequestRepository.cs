namespace OrderPro.Modules.Customers.Domain.VendorBranchAccessRequests;

public interface IVendorBranchAccessRequestRepository
{
    Task<Result> StageIfEligibleAsync(
        VendorBranchAccessRequest request,
        CancellationToken cancellationToken);
}
