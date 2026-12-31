namespace OrderPro.Modules.FieldSales.Application.Visitors.Queries.GetVisitorProfile;

internal sealed record ProfileRow(
    Guid Id,
    Guid UserId,
    string Code,
    Guid? SupervisorId,
    string? SupervisorName,
    Guid? SalesLineId,
    string? SalesLineName,
    Guid? VendorBranchId);
