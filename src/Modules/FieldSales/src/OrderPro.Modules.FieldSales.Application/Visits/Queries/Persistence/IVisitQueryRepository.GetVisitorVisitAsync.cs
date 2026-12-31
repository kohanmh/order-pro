using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.FieldSales.Application.Visitors;
using OrderPro.Modules.FieldSales.Application.Visits.Queries.GetVisitorVisits;
using OrderPro.Modules.FieldSales.Domain.SalesRoutes;
using OrderPro.Modules.FieldSales.Domain.Visitors;
using Visitor = OrderPro.Modules.FieldSales.Domain.Visitors.VisitorProfile;

using OrderPro.Modules.FieldSales.Application.Visits.Queries.GetVisitorVisit;
using OrderPro.Modules.FieldSales.Application.Visits;
using OrderPro.Modules.FieldSales.Application.Visits.Queries;

namespace OrderPro.Modules.FieldSales.Application.Visits.Queries.Persistence;

internal partial interface IVisitQueryRepository : IQueryRepository
{
    Task<RouteVisitSqlRow?> GetVisitorVisitAsync(GetVisitorVisitQuery request, Guid visitorId, CancellationToken cancellationToken);
}
