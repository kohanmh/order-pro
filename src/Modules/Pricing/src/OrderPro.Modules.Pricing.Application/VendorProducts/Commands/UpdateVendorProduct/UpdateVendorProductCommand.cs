using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Pricing.Application.VendorProducts.Commands.UpdateVendorProduct;

public sealed record UpdateVendorProductCommand(
    Guid Id,
    Guid VendorBranchId,
    Guid ProductId,
    bool IsActive,
    int? MinimumQuantity,
    string RowVersion,
    string IdempotencyKey,
    string? VendorSku = null) : ICommand;
