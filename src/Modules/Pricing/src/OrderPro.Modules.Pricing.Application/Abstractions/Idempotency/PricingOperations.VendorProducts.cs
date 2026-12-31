using OrderPro.BuildingBlocks.Application.Idempotency;
using OrderPro.Modules.Pricing.Application.Abstractions.Data;
using OrderPro.Modules.Pricing.Application.VendorProducts.Commands.ArchiveVendorProduct;
using OrderPro.Modules.Pricing.Application.VendorProducts.Commands.CreateVendorProduct;
using OrderPro.Modules.Pricing.Application.VendorProducts.Commands.UpdateVendorProduct;

namespace OrderPro.Modules.Pricing.Application.Abstractions.Idempotency;

internal static partial class PricingOperations
{
    internal static Result<IdempotencyExecution<PricingWriteModule, Result>> ArchiveVendorProduct(
        ArchiveVendorProductCommand request) =>
        Receipt(request.IdempotencyKey, BusinessIdempotencyFingerprint.UpgradeDelimitedV1(false, "vendor-products", request.Id));

    internal static Result<IdempotencyExecution<PricingWriteModule, Result<Guid>>> CreateVendorProduct(
        CreateVendorProductCommand request) =>
        Resource(request.IdempotencyKey, BusinessIdempotencyFingerprint.UpgradeDelimitedV1(false,
            request.VendorBranchId,
            request.ProductId,
            request.VendorSku,
            request.MinimumQuantity,
            request.IsActive));

    internal static Result<IdempotencyExecution<PricingWriteModule, Result>> UpdateVendorProduct(
        UpdateVendorProductCommand request) =>
        Receipt(request.IdempotencyKey, BusinessIdempotencyFingerprint.UpgradeDelimitedV1(false,
            request.Id,
            request.VendorBranchId,
            request.ProductId,
            request.VendorSku,
            request.MinimumQuantity,
            request.IsActive,
            request.RowVersion));
}
