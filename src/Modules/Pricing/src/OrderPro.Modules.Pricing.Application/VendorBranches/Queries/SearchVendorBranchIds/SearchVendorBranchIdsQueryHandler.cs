using OrderPro.Modules.Pricing.Application.VendorBranches.Queries;
using OrderPro.BuildingBlocks.Application.Pagination;

namespace OrderPro.Modules.Pricing.Application.VendorBranches.Queries.SearchVendorBranchIds;

internal sealed class SearchVendorBranchIdsQueryHandler(IVendorBranchQueryRepository repository)
    : IQueryHandler<SearchVendorBranchIdsQuery, IReadOnlyList<Guid>>
{
    public async Task<Result<IReadOnlyList<Guid>>> Handle(
        SearchVendorBranchIdsQuery request,
        CancellationToken cancellationToken)
    {
        (_, _, string term) = PagingNormalizer.Normalize(1, 1, request.SearchTerm);
        if (term.Length == 0)
        {
            return Array.Empty<Guid>();
        }

        IReadOnlyList<Guid> ids = await repository.SearchVendorBranchIdsAsync(term, cancellationToken);

        return Result.Success<IReadOnlyList<Guid>>(ids);
    }
}
