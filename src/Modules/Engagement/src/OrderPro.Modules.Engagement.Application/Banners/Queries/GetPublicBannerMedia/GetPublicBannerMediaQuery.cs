using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Engagement.Application.Banners.Queries.GetPublicBannerMedia;

public sealed record GetPublicBannerMediaQuery(Guid Id) : IQuery<PublicMediaKeyResponse>;

public sealed record PublicMediaKeyResponse(string MediaObjectKey);
