using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;

namespace OrderPro.Modules.Customers.Application.Customers.Queries.GetCustomers;

public sealed record GetCustomersQuery(
    int Page,
    int PageSize,
    string SearchTerm = "",
    string Name = "",
    string Code = "",
    bool? IsActive = null,
    Guid? CustomerCategoryId = null,
    Guid? VendorId = null,
    Guid? VendorBranchId = null,
    bool IncludeDeleted = false,
    string? SortBy = null,
    string? SortDirection = null) : IQuery<PaginatedResult<CustomerItemResponse>>;
