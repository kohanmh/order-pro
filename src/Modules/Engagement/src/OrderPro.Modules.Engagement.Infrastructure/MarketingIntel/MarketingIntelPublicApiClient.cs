using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Engagement.Application.Abstractions.MarketingIntel;
using OrderPro.Modules.Engagement.Domain;
using OrderPro.Modules.MarketingIntel.PublicApi.Segments;

namespace OrderPro.Modules.Engagement.Infrastructure.MarketingIntel;

internal sealed class MarketingIntelPublicApiClient(IMarketingSegmentAudienceApi audience) : IMarketingIntelAudience
{
    public async Task<Result<IReadOnlyList<Guid>>> GetSegmentUserIdsAsync(Guid segmentId, string accessToken, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(accessToken))
        {
            return Result.Failure<IReadOnlyList<Guid>>(EngagementErrors.AccessTokenRequired);
        }

        try
        {
            Result<IReadOnlyList<Guid>> result = await audience.GetSegmentUserIdsAsync(segmentId, cancellationToken);
            if (result.IsSuccess)
            {
                return result;
            }

            return result.Error.Type is ErrorType.Unauthorized or ErrorType.Forbidden
                ? Result.Failure<IReadOnlyList<Guid>>(EngagementErrors.AccessTokenRequired)
                : Result.Success<IReadOnlyList<Guid>>([]);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            return Result.Success<IReadOnlyList<Guid>>([]);
        }
    }
}