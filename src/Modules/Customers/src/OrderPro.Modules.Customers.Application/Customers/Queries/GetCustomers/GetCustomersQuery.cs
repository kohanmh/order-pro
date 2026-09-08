using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;

namespace OrderPro.Modules.Customers.Application.Customers.Queries.GetCustomers;

public record GetCustomersQuery(
    int Page,
    int PageSize,
    string SearchTerm = "",
    string SortColumn = "",
    string SortOrder = "asc") : IQuery<PaginatedResult<CustomerItemResponse>>;

public sealed record CustomerItemResponse(Guid Id, string Name);
