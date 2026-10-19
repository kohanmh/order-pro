using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.Modules.FieldSales.Application.SalesRoutes;

namespace OrderPro.Modules.FieldSales.Application.Visits.Commands.AdminPlan;

public sealed record AdminPlanVisitCommand(
    Guid VisitorId,
    Guid RouteId,
    Guid StoreId,
    DateOnly VisitDate) : ICommand<FieldSalesResourceResponse>;
