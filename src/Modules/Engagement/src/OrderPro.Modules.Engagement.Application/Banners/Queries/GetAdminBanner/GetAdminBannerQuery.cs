using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.Modules.Engagement.Application.Banners.Queries.GetAdminBanners;

namespace OrderPro.Modules.Engagement.Application.Banners.Queries.GetAdminBanner;

public sealed record GetAdminBannerQuery(Guid Id, string AccessToken = "") : IQuery<BannerAdminResponse>;
