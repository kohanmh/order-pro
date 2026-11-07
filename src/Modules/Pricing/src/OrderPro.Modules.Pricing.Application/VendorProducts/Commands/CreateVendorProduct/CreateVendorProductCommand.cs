using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Pricing.Application.VendorProducts.Commands.CreateVendorProduct;

public sealed record CreateVendorProductCommand(
    Guid VendorId,
    Guid VendorBranchId,
    Guid ProductId,
    string IdempotencyKey,
    string? VendorSku = null,
    int? MinimumQuantity = null,
    bool IsActive = true) : ICommand<Guid>;
