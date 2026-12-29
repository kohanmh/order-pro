using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.Modules.Customers.Application.Customers.Queries.Access;
using OrderPro.Modules.Customers.Application.Customers.Queries.GetCustomerCategories;
using OrderPro.Modules.Customers.Application.Customers.Queries.GetCustomerCreditLedger;
using OrderPro.Modules.Customers.Application.Customers.Queries.GetCustomersByIds;
using OrderPro.Modules.Customers.Application.Customers.Queries.GetIntelligenceCustomers;
using OrderPro.Modules.Customers.Application.Customers.Queries.GetAccessibleCustomers;
using OrderPro.Modules.Customers.Application.Customers.Queries.GetCustomer;
using OrderPro.Modules.Customers.Application.Customers.Queries.GetCustomers;
using OrderPro.Modules.Customers.Application.Customers.Queries.SearchCustomers;

namespace OrderPro.Modules.Customers.Application.Customers.Queries;

internal interface ICustomerQueryRepository : IQueryRepository
{
    Task<CustomerResponse?> GetByIdAsync(Guid customerId, CancellationToken cancellationToken);

    Task<IReadOnlyList<AccessibleCustomerResponse>> GetAccessibleAsync(Guid userId, CancellationToken cancellationToken);

    Task<PaginatedResult<CustomerItemResponse>> GetPageAsync(
        CustomerPageFilter filter, CancellationToken cancellationToken);

    Task<SearchCustomersResponse> SearchAsync(
        CustomerSearchScope scope, string? search, CustomerSearchCursor? cursor, int limit, bool all, CancellationToken cancellationToken);

    Task<IReadOnlyList<CustomerNameResponse>> GetCustomersByIdsAsync(
        IReadOnlyList<Guid> ids, CancellationToken cancellationToken, CustomerSearchScope? scope = null);

    Task<IReadOnlyList<IntelligenceCustomerResponse>> GetIntelligenceCustomersAsync(CancellationToken cancellationToken);

    Task<IntelligenceCustomerResponse?> GetIntelligenceCustomerAsync(Guid customerId, CancellationToken cancellationToken);

    Task<bool> CustomerExistsAsync(Guid customerId, CancellationToken cancellationToken);

    Task<IReadOnlyList<CustomerCategoryResponse>> GetAssignedCustomerCategoriesAsync(Guid customerId, CancellationToken cancellationToken);

    Task<(int TotalCount, IReadOnlyList<CustomerCreditLedgerResponse> Items)> GetCustomerCreditLedgerPageAsync(
        Guid? customerId,
        string? changeType,
        string? orderNumber,
        DateTime? fromUtc,
        DateTime? toUtc,
        int page,
        int pageSize,
        CancellationToken cancellationToken);

    Task<bool> CustomerExistsForCreditLedgerAsync(Guid customerId, CancellationToken cancellationToken);
}
