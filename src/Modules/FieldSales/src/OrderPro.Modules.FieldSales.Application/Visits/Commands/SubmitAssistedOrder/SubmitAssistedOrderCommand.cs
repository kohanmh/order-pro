using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.Modules.FieldSales.Application.SalesRoutes;

namespace OrderPro.Modules.FieldSales.Application.Visits.Commands.SubmitAssistedOrder;

public sealed record SubmitAssistedOrderCommand(Guid SubjectId, Guid VisitId, string ClientOperationId)
    : ICommand<FieldSalesResourceResponse>;
