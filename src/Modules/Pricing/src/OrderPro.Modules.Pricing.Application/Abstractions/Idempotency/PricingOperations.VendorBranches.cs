using OrderPro.BuildingBlocks.Application.Idempotency;
using OrderPro.Modules.Pricing.Application.Abstractions.Data;
using OrderPro.Modules.Pricing.Application.VendorBranches.Commands.ArchiveVendorBranch;
using OrderPro.Modules.Pricing.Application.VendorBranches.Commands.CreateVendorBranch;
using OrderPro.Modules.Pricing.Application.VendorBranches.Commands.UpdateVendorBranch;

namespace OrderPro.Modules.Pricing.Application.Abstractions.Idempotency;

internal static partial class PricingOperations
{
    internal static Result<IdempotencyExecution<PricingWriteModule, Result>> ArchiveVendorBranch(
        ArchiveVendorBranchCommand request) =>
        Receipt(request.IdempotencyKey, BusinessIdempotencyFingerprint.UpgradeDelimitedV1(false, "branches", request.Id));

    internal static Result<IdempotencyExecution<PricingWriteModule, Result<Guid>>> CreateVendorBranch(
        CreateVendorBranchCommand request, Guid[] payments, Guid[] deliveries) =>
        Resource(request.IdempotencyKey, BusinessIdempotencyFingerprint.UpgradeDelimitedV1(false,
            request.VendorId,
            request.Name,
            request.Code,
            request.Phone,
            request.Address,
            request.IsActive,
            string.Join(',', payments),
            string.Join(',', deliveries)));

    internal static Result<IdempotencyExecution<PricingWriteModule, Result>> UpdateVendorBranch(
        UpdateVendorBranchCommand request, Guid[] payments, Guid[] deliveries) =>
        Receipt(request.IdempotencyKey, BusinessIdempotencyFingerprint.UpgradeDelimitedV1(false,
            request.Id,
            request.VendorId,
            request.Name,
            request.Code,
            request.Phone,
            request.Address,
            request.IsActive,
            string.Join(',', payments),
            string.Join(',', deliveries),
            request.RowVersion));
}
