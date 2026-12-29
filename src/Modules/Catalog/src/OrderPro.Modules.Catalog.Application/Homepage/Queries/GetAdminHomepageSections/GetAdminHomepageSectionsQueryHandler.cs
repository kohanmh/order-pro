using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Catalog.Application.Homepage.Queries.GetAdminHomepageSections;

internal sealed class GetAdminHomepageSectionsQueryHandler(IHomepageQueryRepository repository)
    : IQueryHandler<GetAdminHomepageSectionsQuery, PaginatedResult<HomepageSectionAdminResponse>>
{
    public async Task<Result<PaginatedResult<HomepageSectionAdminResponse>>> Handle(
        GetAdminHomepageSectionsQuery request,
        CancellationToken cancellationToken)
    {
        (int page, int pageSize, string term) = PagingNormalizer.Normalize(
            request.Page,
            request.PageSize,
            request.SearchTerm);

        (int totalCount, List<SectionRow> rows) = await repository.GetAdminHomepageSectionsAsync(term, page, pageSize, cancellationToken);
        List<HomepageSectionAdminResponse> items =
            await HomepageSectionAdminMapper.MapAsync(rows);

        return new PaginatedResult<HomepageSectionAdminResponse>(items, page, pageSize, totalCount);
    }
}
