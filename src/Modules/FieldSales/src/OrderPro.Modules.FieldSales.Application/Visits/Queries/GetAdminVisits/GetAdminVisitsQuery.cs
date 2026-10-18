using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;

namespace OrderPro.Modules.FieldSales.Application.Visits.Queries.GetAdminVisits;

public sealed record GetAdminVisitsQuery(
    DateOnly? Day,
    string? Status,
    Guid? VisitorId,
    Guid? RouteId,
    int Page,
    int PageSize) : IQuery<PaginatedResult<AdminRouteVisitResponse>>;
