using OrderPro.Modules.Pricing.Application.VendorBranches.Queries;
namespace OrderPro.Modules.Pricing.Application.VendorBranches.Queries.LookupVendorBranches;

internal sealed class LookupVendorBranchesQueryHandler(IVendorBranchQueryRepository repository)
    : IQueryHandler<LookupVendorBranchesQuery, IReadOnlyList<VendorBranchLookupResponse>>
{
    public async Task<Result<IReadOnlyList<VendorBranchLookupResponse>>> Handle(
        LookupVendorBranchesQuery request,
        CancellationToken cancellationToken)
    {
        if (request.Ids is null || request.Ids.Count == 0)
        {
            return Result.Success<IReadOnlyList<VendorBranchLookupResponse>>([]);
        }

        Guid[] distinctIds = [.. request.Ids.Distinct()];

        IReadOnlyList<VendorBranchLookupResponse> items = await repository.LookupVendorBranchesAsync(distinctIds, cancellationToken);

        return Result.Success<IReadOnlyList<VendorBranchLookupResponse>>(items);
    }
}
