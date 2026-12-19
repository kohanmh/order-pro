using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Customers.Application.Abstractions.Data;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.Modules.Customers.Domain.Customers;

namespace OrderPro.Modules.Customers.Application.Customers.Queries.SearchCustomers;

internal sealed class SearchCustomersQueryHandler(ICustomerReadRepository repository)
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

        return await repository.SearchAsync(term.Length == 0 ? null : term, cursor, limit, request.All, cancellationToken);
    }
}
