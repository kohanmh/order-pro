using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.FieldSales.Application.SalesRoutes.Queries.GetVisitorSales;

public sealed record GetVisitorSalesRoutesQuery(
    Guid SubjectId) : IQuery<IReadOnlyList<VisitorSalesRouteResponse>>;
