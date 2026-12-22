namespace OrderPro.Modules.Engagement.Application.Abstractions.Discounts;

internal sealed record DiscountProductContext(
    Guid ProductId,
    Guid VendorId,
    Guid VendorBranchId,
    Guid VendorProductId,
    IReadOnlyCollection<Guid> CategoryIds,
    int PiecesPerCarton);
