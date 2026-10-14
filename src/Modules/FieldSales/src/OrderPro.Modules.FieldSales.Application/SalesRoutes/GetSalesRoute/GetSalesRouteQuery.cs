using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.FieldSales.Application.SalesRoutes;

public sealed record GetSalesRouteQuery(Guid Id) : IQuery<SalesRouteListItemResponse>;
