using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Catalog.Application.Homepage.Queries.GetAdminHomepageSectionProducts;

internal sealed class GetAdminHomepageSectionProductsQueryHandler(IHomepageQueryRepository repository)
    : IQueryHandler<GetAdminHomepageSectionProductsQuery, PaginatedResult<HomepageSectionProductAdminResponse>>
{
    public async Task<Result<PaginatedResult<HomepageSectionProductAdminResponse>>> Handle(
        GetAdminHomepageSectionProductsQuery request,
        CancellationToken cancellationToken)
    {
        (int page, int pageSize, string term) = PagingNormalizer.Normalize(
            request.Page,
            request.PageSize,
            request.SearchTerm);

        Guid? sectionId = request.SectionId is Guid sid && sid != Guid.Empty ? sid : null;

        (int totalCount, List<Row> rows) = await repository.GetAdminHomepageSectionProductsAsync(term, sectionId, page, pageSize, cancellationToken);
        List<HomepageSectionProductAdminResponse> items =
        [
            .. rows.Select(r => new HomepageSectionProductAdminResponse(
                r.Id,
                r.Title,
                new HomepageSectionProductRef(r.ProductId, r.ProductName, r.ProductSku)))
        ];

        return new PaginatedResult<HomepageSectionProductAdminResponse>(items, page, pageSize, totalCount);
    }

    internal sealed record Row(
        Guid Id,
        string Title,
        Guid ProductId,
        string ProductName,
        string ProductSku);
}
