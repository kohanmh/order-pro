using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.Modules.FieldSales.Application.SalesRoutes;

namespace OrderPro.Modules.FieldSales.Application.Visits.Commands.Complete;

public sealed record CompleteVisitCommand(
    Guid SubjectId,
    Guid VisitId,
    string Outcome,
    string? Note,
    Guid? AssistedOrderId) : ICommand<FieldSalesResourceResponse>;
