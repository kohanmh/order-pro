using OrderPro.BuildingBlocks.Application.Idempotency;
using OrderPro.Modules.Pricing.Application.Abstractions.Data;
using OrderPro.Modules.Pricing.Application.VendorPrices.Commands.CreateVendorPrice;
using OrderPro.Modules.Pricing.Application.VendorPrices.Commands.SetVendorPriceActivation;
using OrderPro.Modules.Pricing.Application.VendorPrices.Commands.UpdateVendorPrice;

namespace OrderPro.Modules.Pricing.Application.Abstractions.Idempotency;

internal static partial class PricingOperations
{
    internal static Result<IdempotencyExecution<PricingWriteModule, Result<Guid>>> CreateVendorPrice(
        CreateVendorPriceCommand request) =>
        Resource(request.IdempotencyKey, BusinessIdempotencyFingerprint.UpgradeDelimitedV1(false,
            request.VendorProductId,
            request.CustomerId,
            request.StoreId,
            request.MinimumQuantity,
            request.Price,
            request.UnitCost,
            request.ValidFromUtc,
            request.ValidUntilUtc,
            request.IsActive,
            request.CreatedByUserId));

    internal static Result<IdempotencyExecution<PricingWriteModule, Result>> SetVendorPriceActivation(
        SetVendorPriceActivationCommand request) =>
        Receipt(request.IdempotencyKey, BusinessIdempotencyFingerprint.UpgradeDelimitedV1(false,
            "vendor-prices-activation",
            request.Id,
            request.IsActive));

    internal static Result<IdempotencyExecution<PricingWriteModule, Result>> UpdateVendorPrice(
        UpdateVendorPriceCommand request) =>
        Receipt(request.IdempotencyKey, BusinessIdempotencyFingerprint.UpgradeDelimitedV1(false,
            request.Id,
            request.VendorProductId,
            request.CustomerId,
            request.StoreId,
            request.MinimumQuantity,
            request.Price,
            request.UnitCost,
            request.ValidFromUtc,
            request.ValidUntilUtc,
            request.IsActive,
            request.RowVersion));
}
