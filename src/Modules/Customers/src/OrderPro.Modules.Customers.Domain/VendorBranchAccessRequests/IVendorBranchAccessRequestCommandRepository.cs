namespace OrderPro.Modules.Customers.Domain.VendorBranchAccessRequests;

public interface IVendorBranchAccessRequestCommandRepository
{
    Task<Result> StageIfEligibleAsync(
        VendorBranchAccessRequest request,
        CancellationToken cancellationToken);
}
