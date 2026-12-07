namespace OrderPro.Modules.Ordering.PublicApi;

public sealed record PromotionCartLine(
    Guid ItemId,
    Guid ProductId,
    Guid? VendorId,
    Guid? VendorBranchId,
    int Quantity,
    long UnitPriceMinorUnits,
    int PiecesPerCarton,
    int PackStep,
    IReadOnlyList<Guid> CategoryIds);
