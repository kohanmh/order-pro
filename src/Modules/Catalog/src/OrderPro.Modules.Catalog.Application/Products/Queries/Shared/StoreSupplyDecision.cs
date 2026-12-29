namespace OrderPro.Modules.Catalog.Application.Products.Queries.Shared;

internal sealed record StoreSupplyDecision(
    Guid ProductId,
    bool IsVisible,
    bool IsPurchasable,
    string Reason,
    Guid? VendorId,
    Guid? VendorBranchId,
    Guid? VendorProductId,
    int? MinimumQuantity,
    int? MaximumQuantity,
    int? PackSize);
