using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.Modules.FieldSales.Application.SalesRoutes;

namespace OrderPro.Modules.FieldSales.Application.Visits.Commands.Plan;

public sealed record PlanVisitCommand(
    Guid SubjectId,
    Guid RouteId,
    Guid StoreId,
    Guid CustomerId,
    DateTime VisitDate,
    int Sequence,
    string ClientOperationId) : ICommand<FieldSalesResourceResponse>;
