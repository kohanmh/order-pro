using OrderPro.Modules.FieldSales.Domain.SalesRoutes;

namespace OrderPro.Modules.FieldSales.Application.SalesRoutes;

public sealed record FieldSalesResourceResponse(Guid Id, bool IsReplay);

public sealed record VisitorSalesRouteResponse(Guid Id, string Name, string Code);

public sealed record SalesRouteResponse(
    Guid Id,
    string Name,
    string Code,
    bool IsActive,
    int? CityId,
    Guid? SalesLineId,
    Guid? VerificationPolicyId,
    DateTime CreatedAtUtc,
    string RowVersion);

internal static class SalesRouteMapper
{
    internal static SalesRouteResponse Map(SalesRoute route) =>
        new(
            route.Id,
            route.Name,
            route.Code,
            route.IsActive,
            route.CityId,
            route.SalesLineId,
            route.VerificationPolicyId,
            route.CreatedAtUtc,
            Convert.ToBase64String(route.RowVersion ?? []));

}






