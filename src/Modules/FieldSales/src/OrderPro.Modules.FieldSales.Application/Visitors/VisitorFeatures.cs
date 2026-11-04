namespace OrderPro.Modules.FieldSales.Application.Visitors;

public sealed record VisitorProfileResponse(
    Guid Id,
    Guid UserId,
    string Code,
    Guid? SupervisorId,
    Guid? SalesLineId,
    Guid? VendorBranchId,
    decimal? OutSourceId,
    bool IsActive,
    DateTime CreatedAtUtc,
    string RowVersion);

public sealed record VisitorMeResponse(
    Guid Id,
    string Code,
    string UserName,
    Guid? SupervisorId,
    string SupervisorName,
    Guid? SalesLineId,
    string SalesLineName,
    Guid? VendorBranchId);

public sealed record VisitorAccessScopeResponse(
    bool IsFieldVisitor,
    bool IsCustomerMember,
    bool CanViewWallet,
    bool CanViewAllFinancials,
    bool CanViewAllOrders,
    IReadOnlyCollection<Guid> CustomerIds,
    IReadOnlyCollection<Guid> StoreIds);

public sealed record SalesLineScopeResponse(
    bool Restricted,
    Guid? SalesLineId,
    IReadOnlyCollection<Guid> ProductIds)
{
    public Guid? VendorBranchId { get; init; }
}

/// <summary>
/// Storefront services use this scope to enforce the visitor's sales-line and vendor-branch access.
/// Empty ProductIds means unrestricted by sales line (Python parity). Use validate to check a candidate set.
/// </summary>
public sealed record ValidateSalesLineScopeResponse(
    bool Restricted,
    Guid? SalesLineId,
    IReadOnlyList<Guid> Allowed,
    IReadOnlyList<Guid> Denied);

public sealed record EffectiveVendorBranchResponse(Guid? VendorBranchId);




