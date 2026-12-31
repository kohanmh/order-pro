using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.FieldSales.Application.Visitors;
using OrderPro.Modules.FieldSales.Domain.SalesLines;
using OrderPro.Modules.FieldSales.Domain.Visitors;

using OrderPro.Modules.FieldSales.Application.SalesLineScope.Queries.Get;
using OrderPro.Modules.FieldSales.Application.SalesLineScope;
using OrderPro.Modules.FieldSales.Application.SalesLineScope.Queries;

namespace OrderPro.Modules.FieldSales.Application.SalesLines.Queries.Persistence;

internal partial interface ISalesLineQueryRepository : IQueryRepository
{
    Task<Guid[]> GetSalesLineScopeAsync(Guid salesLineId, CancellationToken cancellationToken);
}
