namespace OrderPro.Modules.Engagement.Domain.Discounts;

public sealed record DiscountLine(
    Guid ItemId,
    Guid ProductId,
    Guid? VendorId,
    int Quantity,
    long UnitPriceMinorUnits,
    int PiecesPerCarton,
    IReadOnlySet<Guid> CategoryIds,
    Guid? VendorBranchId = null)
{
    public long TotalMinorUnits => checked(Quantity * UnitPriceMinorUnits);
}
