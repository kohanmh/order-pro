using OrderPro.Modules.Catalog.Domain.Search;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Catalog.Application.Products.Queries.SearchProductIds;

internal sealed class SearchProductIdsQueryHandler(IProductIdSearchRepository repository)
    : IQueryHandler<SearchProductIdsQuery, IReadOnlyList<Guid>>
{
    public async Task<Result<IReadOnlyList<Guid>>> Handle(
        SearchProductIdsQuery request,
        CancellationToken cancellationToken)
    {
        (_, _, string rawTerm) = PagingNormalizer.Normalize(1, 1, request.SearchTerm);
        if (rawTerm.Length == 0)
        {
            return Array.Empty<Guid>();
        }

        string term = ProductSearchSynonyms.Rewrite(rawTerm);
        if (term.Length == 0)
        {
            term = rawTerm;
        }

        string normalized = PersianSearchNormalizer.NormalizeCollapsed(term);
        string rawNormalized = PersianSearchNormalizer.NormalizeCollapsed(rawTerm);

        return Result.Success(await repository.SearchAsync(
            term, rawTerm, normalized, rawNormalized, request.IncludeInactive, cancellationToken));
    }
}
