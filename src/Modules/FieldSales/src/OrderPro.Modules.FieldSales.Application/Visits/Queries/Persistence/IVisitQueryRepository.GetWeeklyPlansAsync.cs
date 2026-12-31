using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.FieldSales.Application.Abstractions.Customers;
using OrderPro.Modules.FieldSales.Application.Visitors;
using OrderPro.Modules.FieldSales.Domain.Visitors;
using Visitor = OrderPro.Modules.FieldSales.Domain.Visitors.VisitorProfile;

using OrderPro.Modules.FieldSales.Application.Visits.Queries.GetWeeklyPlans;
using OrderPro.Modules.FieldSales.Application.Visits;
using OrderPro.Modules.FieldSales.Application.Visits.Queries;

namespace OrderPro.Modules.FieldSales.Application.Visits.Queries.Persistence;

internal partial interface IVisitQueryRepository : IQueryRepository
{
    Task<List<WeeklyPlanVisitRow>> GetWeeklyPlansAsync(Guid visitorId, DateOnly weekStart, DateOnly weekEnd, CancellationToken cancellationToken);
}
