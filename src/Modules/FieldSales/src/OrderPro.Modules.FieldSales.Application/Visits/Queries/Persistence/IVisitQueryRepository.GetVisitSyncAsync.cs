using System.Globalization;
using System.Text;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.FieldSales.Application.Abstractions.Concurrency;
using OrderPro.Modules.FieldSales.Application.Visitors;
using OrderPro.Modules.FieldSales.Application.Visits.Queries.GetVisitorVisits;
using OrderPro.Modules.FieldSales.Domain;
using OrderPro.Modules.FieldSales.Domain.Visitors;
using Visitor = OrderPro.Modules.FieldSales.Domain.Visitors.VisitorProfile;

using OrderPro.Modules.FieldSales.Application.Visits.Queries.GetVisitSync;
using OrderPro.Modules.FieldSales.Application.Visits;
using OrderPro.Modules.FieldSales.Application.Visits.Queries;

namespace OrderPro.Modules.FieldSales.Application.Visits.Queries.Persistence;

internal partial interface IVisitQueryRepository : IQueryRepository
{
    Task<List<RouteVisitResponse>> GetVisitSyncAsync(Guid visitorId, DateTime? afterUtc, Guid afterId, int take, CancellationToken cancellationToken);
}
