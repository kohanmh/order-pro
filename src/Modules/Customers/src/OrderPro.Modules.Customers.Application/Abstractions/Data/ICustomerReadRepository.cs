using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.Modules.Customers.Application.Customers.Queries.GetAccessibleCustomers;
using OrderPro.Modules.Customers.Application.Customers.Queries.GetCustomer;
using OrderPro.Modules.Customers.Application.Customers.Queries.GetCustomers;
using OrderPro.Modules.Customers.Application.Customers.Queries.SearchCustomers;

namespace OrderPro.Modules.Customers.Application.Abstractions.Data;

public interface ICustomerReadRepository : IReadRepository
{
    Task<CustomerResponse?> GetByIdAsync(Guid customerId, CancellationToken cancellationToken);

    Task<IReadOnlyList<AccessibleCustomerResponse>> GetAccessibleAsync(Guid userId, CancellationToken cancellationToken);

    Task<PaginatedResult<CustomerItemResponse>> GetPageAsync(
        CustomerPageFilter filter, CancellationToken cancellationToken);

    Task<SearchCustomersResponse> SearchAsync(
        string? search, CustomerSearchCursor? cursor, int limit, bool all, CancellationToken cancellationToken);
}
