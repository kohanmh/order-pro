using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;

namespace OrderPro.Modules.FieldSales.Application.SalesRoutes.Queries.GetSalesRoutes;

public sealed record SalesRouteNamedRef(Guid Id, string Name);

public sealed record SalesRouteListItemResponse(
    Guid Id,
    string Name,
    string Code,
    bool IsActive,
    int? CityId,
    SalesRouteNamedRef? SalesLine,
    SalesRouteNamedRef? VerificationPolicy,
    DateTime CreatedAtUtc,
    string RowVersion);

public sealed record GetSalesRoutesQuery(
    int Page,
    int PageSize,
    string SearchTerm = "",
    Guid? SalesLineId = null,
    Guid? VerificationPolicyId = null,
    bool? IsActive = null) : IQuery<PaginatedResult<SalesRouteListItemResponse>>;
