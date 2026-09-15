using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Engagement.Application.Banners.Queries.GetHomepageBanners;

public sealed record GetHomepageBannersQuery() : IQuery<IReadOnlyList<HomepageBannerResponse>>;

public sealed record HomepageBannerResponse(
    Guid Id,
    string Title,
    string ImagePath,
    string TargetPath,
    int SortOrder);
