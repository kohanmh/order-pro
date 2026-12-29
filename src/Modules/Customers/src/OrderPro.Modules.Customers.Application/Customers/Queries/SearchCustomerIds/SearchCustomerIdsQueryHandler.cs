using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.Modules.Customers.Application.Customers.Queries;

namespace OrderPro.Modules.Customers.Application.Customers.Queries.SearchCustomerIds;

internal sealed class SearchCustomerIdsQueryHandler(ICustomerQueryRepository repository)
    : IQueryHandler<SearchCustomerIdsQuery, IReadOnlyList<Guid>>
{
    public async Task<Result<IReadOnlyList<Guid>>> Handle(SearchCustomerIdsQuery request, CancellationToken cancellationToken)
    {
        (_, _, string term) = PagingNormalizer.Normalize(1, 1, request.SearchTerm);
        return Result.Success(term.Length == 0 ? [] : await repository.SearchCustomerIdsAsync(term, cancellationToken));
    }
}
