using OrderPro.Modules.Pricing.Application.VendorBranches.Queries;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.Modules.Pricing.Domain.VendorBranches;

namespace OrderPro.Modules.Pricing.Application.VendorBranches.Queries.GetBranchCoverage;

internal sealed class GetBranchCoverageQueryHandler(
    IVendorBranchQueryRepository repository)
    : IQueryHandler<GetBranchCoverageQuery, IReadOnlyList<BranchCoverageResponse>>
{
    public async Task<Result<IReadOnlyList<BranchCoverageResponse>>> Handle(GetBranchCoverageQuery request, CancellationToken cancellationToken)
    {
        List<BranchCoverageResponse> rows = await repository.GetBranchCoverageAsync(request.BranchId, cancellationToken);

        if (rows.Count == 0)
        {
            return Result.Failure<IReadOnlyList<BranchCoverageResponse>>(VendorBranchErrors.NotFound(request.BranchId));
        }

        List<BranchCoverageResponse> mapped = rows.ConvertAll(row => row.PublishedAtUtc is DateTime published
            ? row with { PublishedAtUtc = DateTime.SpecifyKind(published, DateTimeKind.Utc) }
            : row);
        (_, _, string term) = PagingNormalizer.Normalize(1, 1, request.SearchTerm);
        if (term.Length == 0)
        {
            return mapped;
        }

        return mapped
            .Where(row =>
                row.Id.ToString().Contains(term, StringComparison.OrdinalIgnoreCase)
                || row.Name.Contains(term, StringComparison.OrdinalIgnoreCase))
            .ToList();
    }
}
