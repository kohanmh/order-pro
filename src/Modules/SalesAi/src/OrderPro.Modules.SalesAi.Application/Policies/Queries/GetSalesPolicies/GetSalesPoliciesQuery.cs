using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;

namespace OrderPro.Modules.SalesAi.Application.Policies.Queries.GetSalesPolicies;

public sealed record GetSalesPoliciesQuery(
    int Page,
    int PageSize,
    string SearchTerm = "") : IQuery<PaginatedResult<SalesPolicyItemResponse>>;
