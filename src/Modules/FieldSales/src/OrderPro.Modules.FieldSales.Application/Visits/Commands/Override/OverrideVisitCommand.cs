using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.Modules.FieldSales.Application.Visits.Queries.GetAdminVisits;

namespace OrderPro.Modules.FieldSales.Application.Visits.Commands.Override;

public sealed record OverrideVisitCommand(Guid VisitId, Guid ActorId, string Reason, bool HasManagePermission)
    : ICommand<AdminRouteVisitResponse>;
