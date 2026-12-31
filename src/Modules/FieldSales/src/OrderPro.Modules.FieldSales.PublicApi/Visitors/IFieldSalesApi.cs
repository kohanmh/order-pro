namespace OrderPro.Modules.FieldSales.PublicApi;

public enum FieldSalesVisitorScopeStatus
{
    Available,
    Unavailable
}

public sealed record FieldSalesVisitorScope(
    bool Restricted,
    Guid? SalesLineId,
    Guid? VendorBranchId,
    IReadOnlySet<Guid> ProductIds);

public sealed record FieldSalesVisitorScopeLookup(
    FieldSalesVisitorScopeStatus Status,
    FieldSalesVisitorScope? Scope);

public interface IFieldSalesApi
{
    Task<FieldSalesVisitorScopeLookup> GetVisitorSalesScopeAsync(
        Guid subjectId,
        CancellationToken cancellationToken = default);
}
