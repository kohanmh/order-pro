using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.FieldSales.Application.SalesRoutes.Queries.GetSalesRoutes;

public sealed record SalesRouteNamedRef(Guid Id, string Name);

public sealed record SalesRouteListItemResponse(
    Guid Id,
    string Name,
    string Code,
    bool IsActive,
    int? CityId,
    SalesRouteNamedRef? SalesLine,
    SalesRouteNamedRef? VerificationPolicy,
    DateTime CreatedAtUtc,
    string RowVersion);

public sealed record GetSalesRoutesQuery() : IQuery<IReadOnlyList<SalesRouteListItemResponse>>;
