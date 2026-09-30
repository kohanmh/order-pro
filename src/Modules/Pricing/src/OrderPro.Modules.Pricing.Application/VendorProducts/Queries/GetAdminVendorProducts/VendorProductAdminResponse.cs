namespace OrderPro.Modules.Pricing.Application.VendorProducts.Queries.GetAdminVendorProducts;

public sealed record VendorProductAdminResponse(
    Guid Id,
    Guid VendorBranchId,
    Guid ProductId,
    string? VendorSku,
    int MinimumQuantity,
    bool IsActive,
    DateTime CreatedAtUtc,
    DateTime UpdatedAtUtc,
    string RowVersion,
    string? ProductName,
    string? VendorName);
