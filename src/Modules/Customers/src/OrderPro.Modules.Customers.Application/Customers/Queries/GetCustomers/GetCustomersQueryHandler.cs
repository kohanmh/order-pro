using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Customers.Application.Abstractions.Data;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.Modules.Customers.Domain.Customers;

namespace OrderPro.Modules.Customers.Application.Customers.Queries.GetCustomers;

internal sealed class GetCustomersQueryHandler(ICustomerReadRepository repository)
    : IQueryHandler<GetCustomersQuery, PaginatedResult<CustomerItemResponse>>
{
    public async Task<Result<PaginatedResult<CustomerItemResponse>>> Handle(
        GetCustomersQuery request,
        CancellationToken cancellationToken)
    {
        (int page, int pageSize, string term) = PagingNormalizer.Normalize(request.Page, request.PageSize, request.SearchTerm);
        Result<(string SortKey, bool SortDescending)> sort = ResolveSort(request.SortBy, request.SortDirection);
        if (sort.IsFailure)
        {
            return Result.Failure<PaginatedResult<CustomerItemResponse>>(sort.Error);
        }

        (string sortKey, bool sortDescending) = sort.Value;
        var filter = new CustomerPageFilter(page, pageSize, term, request.IsActive, request.CustomerCategoryId,
            request.VendorId, request.VendorBranchId, request.IncludeDeleted, sortKey, sortDescending);
        return await repository.GetPageAsync(filter, cancellationToken);
    }

    /// <summary>
    /// Empty sortBy → CreatedAt descending (newest first). Non-empty sortDirection is always
    /// validated; invalid values fail even when sortBy is omitted. Supported sortBy: name.
    /// </summary>
    internal static Result<(string SortKey, bool SortDescending)> ResolveSort(string? sortBy, string? sortDirection)
    {
        string direction = (sortDirection ?? string.Empty).Trim();
        bool? descending = null;
        if (direction.Length > 0)
        {
            descending = direction.ToUpperInvariant() switch
            {
                "ASC" => false,
                "DESC" => true,
                _ => null
            };
            if (descending is null)
            {
                return Result.Failure<(string, bool)>(CustomerErrors.InvalidSortDirection);
            }
        }

        string key = (sortBy ?? string.Empty).Trim();
        if (key.Length == 0)
        {
            return ("createdAt", descending ?? true);
        }

        string? resolvedKey = key.ToUpperInvariant() switch
        {
            "NAME" => "name",
            _ => null
        };
        if (resolvedKey is null)
        {
            return Result.Failure<(string, bool)>(CustomerErrors.InvalidSortField);
        }

        return (resolvedKey, descending ?? false);
    }
}
