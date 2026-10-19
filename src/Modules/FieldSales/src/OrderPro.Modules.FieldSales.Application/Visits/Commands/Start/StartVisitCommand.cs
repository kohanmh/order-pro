using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.Modules.FieldSales.Application.SalesRoutes;

namespace OrderPro.Modules.FieldSales.Application.Visits.Commands.Start;

public sealed record StartVisitCommand(Guid SubjectId, Guid VisitId) : ICommand<FieldSalesResourceResponse>;
