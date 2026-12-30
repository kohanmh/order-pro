using OrderPro.Modules.Pricing.Application.VendorBranches.Queries;
namespace OrderPro.Modules.Pricing.Application.VendorBranches.Queries.GetVendorBranchProductIds;

internal sealed class GetVendorBranchProductIdsQueryHandler(IVendorBranchQueryRepository repository)
    : IQueryHandler<GetVendorBranchProductIdsQuery, IReadOnlyList<Guid>>
{
    public async Task<Result<IReadOnlyList<Guid>>> Handle(
        GetVendorBranchProductIdsQuery request,
        CancellationToken cancellationToken)
    {
        return Result.Success<IReadOnlyList<Guid>>(await repository.GetVendorBranchProductIdsAsync(request.VendorBranchId, cancellationToken));
    }
}
