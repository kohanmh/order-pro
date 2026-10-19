using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.Modules.FieldSales.Application.Visitors;

namespace OrderPro.Modules.FieldSales.Application.SalesLineScope.Queries.Get;

public sealed record GetSalesLineScopeQuery(Guid SubjectId) : IQuery<SalesLineScopeResponse>;
