using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.FieldSales.Application.SalesRoutes.Commands.Create;

public sealed record CreateSalesRouteCommand(
    string Name,
    string Code,
    int? CityId,
    Guid? SalesLineId,
    Guid? VerificationPolicyId,
    bool IsActive) : ICommand<FieldSalesResourceResponse>;

