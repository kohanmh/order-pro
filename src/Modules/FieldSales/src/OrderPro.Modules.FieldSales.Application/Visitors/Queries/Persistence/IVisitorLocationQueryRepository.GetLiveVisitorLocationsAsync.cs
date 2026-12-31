using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Domain;

using OrderPro.Modules.FieldSales.Application.Visitors.Queries.GetLiveLocations;
using OrderPro.Modules.FieldSales.Application.Visitors;
using OrderPro.Modules.FieldSales.Application.Visitors.Queries;

namespace OrderPro.Modules.FieldSales.Application.Visitors.Queries.Persistence;

internal partial interface IVisitorLocationQueryRepository : IQueryRepository
{
    Task<LiveVisitorLocationResponse[]> GetLiveVisitorLocationsAsync(GetLiveVisitorLocationsQuery request, DateTime onlineAfterUtc, CancellationToken cancellationToken);
}
