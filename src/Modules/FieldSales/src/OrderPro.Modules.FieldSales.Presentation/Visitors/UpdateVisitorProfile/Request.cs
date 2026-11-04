namespace OrderPro.Modules.FieldSales.Presentation.Visitors.UpdateVisitorProfile;

internal sealed class Request
{
    public Guid UserId { get; init; }
    public string Code { get; init; } = string.Empty;
    public Guid? SupervisorId { get; init; }
    public Guid? SalesLineId { get; init; }
    public Guid? VendorBranchId { get; init; }
    public decimal? OutSourceId { get; init; }
    public bool IsActive { get; init; } = true;
    public string RowVersion { get; init; } = string.Empty;
}
