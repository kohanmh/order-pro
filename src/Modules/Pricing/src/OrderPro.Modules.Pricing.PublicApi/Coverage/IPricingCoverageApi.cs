using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Pricing.PublicApi;

public interface IPricingCoverageApi
{
    Task<Result<IReadOnlyList<PricingCoverageMatch>>> MatchCoverageAsync(
        decimal longitude, decimal latitude, CancellationToken cancellationToken = default) =>
        Task.FromResult(Result.Failure<IReadOnlyList<PricingCoverageMatch>>(
            Error.Problem("Coverage.Unavailable", "پوشش شعب در دسترس نیست.")));
}