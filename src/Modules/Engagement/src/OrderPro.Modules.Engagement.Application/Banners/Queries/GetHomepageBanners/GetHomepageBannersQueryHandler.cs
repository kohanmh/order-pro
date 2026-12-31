using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Application.Storage;
using OrderPro.BuildingBlocks.Domain;
namespace OrderPro.Modules.Engagement.Application.Banners.Queries.GetHomepageBanners;

internal sealed class GetHomepageBannersQueryHandler(
    IBannerQueryRepository queries,
    IStorageProvider storage,
    IDateTimeProvider dateTimeProvider)
    : IQueryHandler<GetHomepageBannersQuery, IReadOnlyList<HomepageBannerResponse>>
{
    public async Task<Result<IReadOnlyList<HomepageBannerResponse>>> Handle(
        GetHomepageBannersQuery request,
        CancellationToken cancellationToken)
    {
        (_, _, string term) = PagingNormalizer.Normalize(1, 1, request.SearchTerm);
        string? search = term.Length == 0 ? null : term;

        Guid customerId = request.CustomerId ?? Guid.Empty;
        Guid[] customerCategoryIds = request.CustomerCategoryIds?
            .Where(x => x != Guid.Empty)
            .Distinct()
            .ToArray() ?? [];
        IReadOnlyList<HomepageBannerRow> rows = await queries.GetHomepageAsync(
            customerId, customerCategoryIds, search, dateTimeProvider.UtcNow, cancellationToken);

        HomepageBannerResponse[] items = rows
            .Select(x => new HomepageBannerResponse(
                x.Id,
                x.Title,
                string.IsNullOrEmpty(x.MediaObjectKey)
                    ? $"/v1/engagement/public/banners/{x.Id:D}/media"
                    : storage.ToPublicPath(x.MediaObjectKey),
                x.TargetPath,
                x.SortOrder))
            .ToArray();

        return items;
    }

}
