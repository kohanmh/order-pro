using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Pricing.Application.VendorProducts.Commands.CreateVendorProduct;

public sealed record CreateVendorProductCommand(
    Guid VendorBranchId,
    Guid ProductId,
    string IdempotencyKey,
    string? VendorSku = null,
    int MinimumQuantity = 1,
    bool IsActive = true) : ICommand<Guid>;
