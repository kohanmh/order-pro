using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.Modules.FieldSales.Application.SalesRoutes.Queries.GetSalesRoutes;

namespace OrderPro.Modules.FieldSales.Application.SalesRoutes.Queries.GetSalesRoute;

public sealed record GetSalesRouteQuery(Guid Id) : IQuery<SalesRouteListItemResponse>;
