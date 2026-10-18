using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.FieldSales.Application.SalesRoutes.Commands.Update;

public sealed record UpdateSalesRouteCommand(
    Guid RouteId,
    string Name,
    string Code,
    int? CityId,
    Guid? SalesLineId,
    Guid? VerificationPolicyId,
    bool IsActive,
    string RowVersion) : ICommand<SalesRouteResponse>;

