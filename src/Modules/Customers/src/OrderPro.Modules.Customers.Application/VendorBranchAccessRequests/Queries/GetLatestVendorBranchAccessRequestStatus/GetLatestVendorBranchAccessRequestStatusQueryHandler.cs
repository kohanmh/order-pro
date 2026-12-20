using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Customers.Domain.VendorBranchAccessRequests;

namespace OrderPro.Modules.Customers.Application.VendorBranchAccessRequests.Queries.GetLatestVendorBranchAccessRequestStatus;

internal sealed class GetLatestVendorBranchAccessRequestStatusQueryHandler(IVendorBranchAccessRequestsQueryRepository repository)
    : IQueryHandler<GetLatestVendorBranchAccessRequestStatusQuery, VendorBranchAccessRequestStatus?>
{
    public async Task<Result<VendorBranchAccessRequestStatus?>> Handle(
        GetLatestVendorBranchAccessRequestStatusQuery request,
        CancellationToken cancellationToken)
    {

        int? status = await repository.GetLatestVendorBranchAccessRequestStatusAsync(request.CustomerId, request.StoreId, request.VendorId, cancellationToken);

        return Result.Success((VendorBranchAccessRequestStatus?)status);
    }
}
