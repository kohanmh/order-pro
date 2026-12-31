using OrderPro.BuildingBlocks.Application.Idempotency;
using OrderPro.Modules.Pricing.Application.Abstractions.Data;
using OrderPro.Modules.Pricing.Application.Vendors.Commands.ArchiveVendor;
using OrderPro.Modules.Pricing.Application.Vendors.Commands.CreateVendor;
using OrderPro.Modules.Pricing.Application.Vendors.Commands.UpdateVendor;

namespace OrderPro.Modules.Pricing.Application.Abstractions.Idempotency;

internal static partial class PricingOperations
{
    internal static Result<IdempotencyExecution<PricingWriteModule, Result>> ArchiveVendor(
        ArchiveVendorCommand request) =>
        Receipt(request.IdempotencyKey, BusinessIdempotencyFingerprint.UpgradeDelimitedV1(false, "vendors", request.Id));

    internal static Result<IdempotencyExecution<PricingWriteModule, Result<Guid>>> CreateVendor(
        CreateVendorCommand request) =>
        Resource(request.IdempotencyKey, BusinessIdempotencyFingerprint.UpgradeDelimitedV1(false,
            request.Name,
            request.Code,
            request.Phone,
            request.Address,
            request.EconomicCode,
            request.ImagePath,
            request.IsActive));

    internal static Result<IdempotencyExecution<PricingWriteModule, Result>> UpdateVendor(
        UpdateVendorCommand request) =>
        Receipt(request.IdempotencyKey, BusinessIdempotencyFingerprint.UpgradeDelimitedV1(false,
            request.Id,
            request.Name,
            request.Code,
            request.Phone,
            request.Address,
            request.EconomicCode,
            request.ImagePath,
            request.IsActive,
            request.RowVersion));
}
