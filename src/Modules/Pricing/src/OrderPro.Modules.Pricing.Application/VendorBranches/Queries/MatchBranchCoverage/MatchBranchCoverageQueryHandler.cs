using OrderPro.Modules.Pricing.Application.VendorBranches.Queries;

namespace OrderPro.Modules.Pricing.Application.VendorBranches.Queries.MatchBranchCoverage;

internal sealed class MatchBranchCoverageQueryHandler(
    IVendorBranchQueryRepository repository)
    : IQueryHandler<MatchBranchCoverageQuery, IReadOnlyList<BranchCoverageMatchResponse>>
{
    public async Task<Result<IReadOnlyList<BranchCoverageMatchResponse>>> Handle(MatchBranchCoverageQuery request, CancellationToken cancellationToken)
    {
        if (request.Longitude is < -180 or > 180 || request.Latitude is < -90 or > 90)
        {
            return Result.Failure<IReadOnlyList<BranchCoverageMatchResponse>>(Error.Problem("Coverage.InvalidPoint", "مختصات فروشگاه معتبر نیست."));
        }

        return Result.Success<IReadOnlyList<BranchCoverageMatchResponse>>(await repository.MatchBranchCoverageAsync(request.Longitude, request.Latitude, cancellationToken));

    }
}
