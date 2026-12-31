using OrderPro.Modules.Ordering.Application.Admin.Queries.Persistence;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.Modules.Catalog.PublicApi;

namespace OrderPro.Modules.Ordering.Application.Admin.Queries.GetAdminCartItems;

internal sealed class GetAdminCartItemsQueryHandler(
    IAdminQueryRepository repository,
    ICatalogProductDirectoryApi catalog)
    : IQueryHandler<GetAdminCartItemsQuery, PaginatedResult<AdminCartItemResponse>>
{
    public async Task<Result<PaginatedResult<AdminCartItemResponse>>> Handle(
        GetAdminCartItemsQuery request,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        (int page, int pageSize, string term) = PagingNormalizer.Normalize(
            request.Page,
            request.PageSize,
            request.SearchTerm);
        Guid? cartId = request.CartId is Guid id && id != Guid.Empty ? id : null;
        string? search = term.Length == 0 ? null : term;

        Guid[] matchedProductIds = [];
        if (search is not null)
        {
            matchedProductIds =
            [
                .. (await catalog.SearchProductIdsAsync(search, includeInactive: true, cancellationToken))
                    .Where(item => item != Guid.Empty)
                    .Distinct()
            ];
        }

        bool hasProductMatch = matchedProductIds.Length > 0;

        (int totalCount, IReadOnlyList<AdminCartItemResponse> items) = await repository.GetAdminCartItemsAsync(cartId, search, hasProductMatch, matchedProductIds, page, pageSize, cancellationToken);
        return new PaginatedResult<AdminCartItemResponse>(items.ToList(), page, pageSize, totalCount);
    }
}
