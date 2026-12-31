using OrderPro.Modules.Engagement.Domain.Banners;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Engagement.Application.Banners.Queries.GetPublicBannerMedia;

internal sealed class GetPublicBannerMediaQueryHandler(
    IBannerQueryRepository queries,
    IDateTimeProvider dateTimeProvider)
    : IQueryHandler<GetPublicBannerMediaQuery, PublicMediaKeyResponse>
{
    public async Task<Result<PublicMediaKeyResponse>> Handle(
        GetPublicBannerMediaQuery request,
        CancellationToken cancellationToken)
    {
        string? key = await queries.GetMediaAsync(request.Id, dateTimeProvider.UtcNow, cancellationToken);
        return key is null
            ? Result.Failure<PublicMediaKeyResponse>(BannerErrors.NotFound(request.Id))
            : new PublicMediaKeyResponse(key);
    }
}
