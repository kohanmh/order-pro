using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.Modules.Customers.Application.Stores.Queries;

namespace OrderPro.Modules.Customers.Application.Stores.Queries.SearchStoreIds;

internal sealed class SearchStoreIdsQueryHandler(IStoreQueryRepository repository)
    : IQueryHandler<SearchStoreIdsQuery, IReadOnlyList<Guid>>
{
    public async Task<Result<IReadOnlyList<Guid>>> Handle(SearchStoreIdsQuery request, CancellationToken cancellationToken)
    {
        (_, _, string term) = PagingNormalizer.Normalize(1, 1, request.SearchTerm);
        return Result.Success(term.Length == 0 ? [] : await repository.SearchStoreIdsAsync(term, cancellationToken));
    }
}
