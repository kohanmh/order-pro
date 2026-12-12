namespace OrderPro.Modules.Ordering.PublicApi;

public sealed record OrderingOrderItemLookup(
    Guid Id,
    Guid OrderId,
    Guid ProductId,
    int Quantity,
    Guid? VendorBranchId);
