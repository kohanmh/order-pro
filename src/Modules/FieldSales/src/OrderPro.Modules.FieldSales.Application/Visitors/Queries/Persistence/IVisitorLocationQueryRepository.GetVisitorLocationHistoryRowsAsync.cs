using OrderPro.Modules.FieldSales.Application.Visitors.Queries.Persistence;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.FieldSales.Domain.Visitors;

using OrderPro.Modules.FieldSales.Application.Visitors.Queries.GetLocationHistory;
using OrderPro.Modules.FieldSales.Application.Visitors;
using OrderPro.Modules.FieldSales.Application.Visitors.Queries;

namespace OrderPro.Modules.FieldSales.Application.Visitors.Queries.Persistence;

internal partial interface IVisitorLocationQueryRepository : IQueryRepository
{
    Task<VisitorTrackPointResponse[]> GetVisitorLocationHistoryRowsAsync(GetVisitorLocationHistoryQuery request, DateTime fromUtc, DateTime toUtc, CancellationToken cancellationToken);
}
