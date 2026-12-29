using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.Modules.Customers.Application.Customers.Queries.Access;
using OrderPro.Modules.Customers.Domain.Customers;

namespace OrderPro.Modules.Customers.Application.Customers.Queries.SearchCustomers;

internal sealed class SearchCustomersQueryHandler(ICustomerQueryRepository repository, ICustomerSearchScope authorization)
    : IQueryHandler<SearchCustomersQuery, SearchCustomersResponse>
{
    private const int DefaultLimit = 20;

    public async Task<Result<SearchCustomersResponse>> Handle(
        SearchCustomersQuery request,
        CancellationToken cancellationToken)
    {
        (_, int limit, string term) = PagingNormalizer.Normalize(1, request.Limit, request.Search, DefaultLimit);
        var cursor = CustomerSearchCursor.Decode(request.Cursor);
        if (!string.IsNullOrWhiteSpace(request.Cursor) && cursor is null)
        {
            return Result.Failure<SearchCustomersResponse>(CustomerErrors.InvalidCursor);
        }

        Result<CustomerSearchScope> access = await authorization.ResolveAsync(request.UserId, cancellationToken);
        if (access.IsFailure)
        {
            return Result.Failure<SearchCustomersResponse>(access.Error);
        }

        return await repository.SearchAsync(access.Value, term.Length == 0 ? null : term, cursor, limit, request.All, cancellationToken);
    }
}
