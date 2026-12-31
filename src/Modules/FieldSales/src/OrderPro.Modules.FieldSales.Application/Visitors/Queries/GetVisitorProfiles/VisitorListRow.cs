namespace OrderPro.Modules.FieldSales.Application.Visitors.Queries.GetVisitorProfiles;

internal sealed record VisitorListRow(
    Guid Id,
    Guid UserId,
    string Code,
    Guid? SupervisorId,
    string? SupervisorName,
    Guid? SalesLineId,
    string? SalesLineName,
    Guid? VendorBranchId,
    decimal? OutSourceId,
    bool IsActive,
    DateTime CreatedAtUtc,
    byte[] RowVersion);
