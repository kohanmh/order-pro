using OrderPro.Modules.Catalog.Domain.Search;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Catalog.Application.Products.Queries.GetIntelligenceProducts;

internal sealed class GetIntelligenceProductsQueryHandler(IIntelligenceProductQueryRepository repository)
    : IQueryHandler<GetIntelligenceProductsQuery, PaginatedResult<IntelligenceProductResponse>>
{
    public async Task<Result<PaginatedResult<IntelligenceProductResponse>>> Handle(
        GetIntelligenceProductsQuery request,
        CancellationToken cancellationToken)
    {
        (int page, int pageSize, string term) = PagingNormalizer.Normalize(
            request.Page,
            request.PageSize,
            request.SearchTerm);

        string normalized = PersianSearchNormalizer.NormalizeCollapsed(term);

        (int totalCount, List<IntelligenceProductResponse> items) =
            await repository.GetIntelligenceProductsAsync(term, normalized, page, pageSize, cancellationToken);
        return new PaginatedResult<IntelligenceProductResponse>(items, page, pageSize, totalCount);
    }
}
