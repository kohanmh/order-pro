using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.FieldSales.Application.Abstractions.Identity;
using OrderPro.Modules.FieldSales.Domain;
using OrderPro.BuildingBlocks.Application.Pagination;

using OrderPro.Modules.FieldSales.Application.Visitors.Queries.SearchVisitors;
using OrderPro.Modules.FieldSales.Application.Visitors;
using OrderPro.Modules.FieldSales.Application.Visitors.Queries;

namespace OrderPro.Modules.FieldSales.Application.Visitors.Queries.Persistence;

internal partial interface IVisitorQueryRepository : IQueryRepository
{
    Task<List<VisitorRow>> SearchVisitorsAsync(SearchVisitorsQuery request, string? search, VisitorSearchCursor? cursor, int take, CancellationToken cancellationToken);
}
