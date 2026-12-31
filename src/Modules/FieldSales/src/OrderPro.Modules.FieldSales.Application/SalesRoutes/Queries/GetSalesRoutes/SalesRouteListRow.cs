namespace OrderPro.Modules.FieldSales.Application.SalesRoutes.Queries.GetSalesRoutes;

internal sealed record SalesRouteListRow(
    Guid Id,
    string Name,
    string Code,
    bool IsActive,
    int? CityId,
    Guid? SalesLineId,
    string? SalesLineName,
    Guid? VerificationPolicyId,
    string? VerificationPolicyName,
    DateTime CreatedAtUtc,
    byte[] RowVersion);
