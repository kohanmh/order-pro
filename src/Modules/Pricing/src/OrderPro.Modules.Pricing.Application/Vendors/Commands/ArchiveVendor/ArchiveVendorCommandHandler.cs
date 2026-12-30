using OrderPro.BuildingBlocks.Application.Idempotency;
using OrderPro.Modules.Pricing.Domain.Vendors;
using OrderPro.Modules.Pricing.Application.Abstractions.Data;
using OrderPro.Modules.Pricing.Application.Abstractions.Idempotency;

namespace OrderPro.Modules.Pricing.Application.Vendors.Commands.ArchiveVendor;

internal sealed class ArchiveVendorCommandHandler(
    IVendorCommandRepository vendorRepository,
    IBusinessIdempotencyStore<PricingWriteModule> idempotency,
    IDateTimeProvider dateTimeProvider,
    IUnitOfWork unitOfWork) : ICommandHandler<ArchiveVendorCommand>
{
    public async Task<Result> Handle(ArchiveVendorCommand request, CancellationToken cancellationToken)
    {
        VersionedBusinessFingerprint fingerprint = BusinessIdempotencyFingerprint.UpgradeDelimitedV1(false, "vendors", request.Id);
        Result<BusinessIdempotencyRequest> operation = PricingIdempotency.CreateRequest(request.IdempotencyKey, fingerprint);
        if (operation.IsFailure)
        {
            return Result.Failure(operation.Error);
        }


        async Task<Result> StageAsync(CancellationToken token)
        {
            BusinessIdempotencyResult reservation = await idempotency.ReserveAsync(operation.Value, token);
            if (reservation.Status != BusinessIdempotencyStatus.Reserved)
            {
                return reservation.Status == BusinessIdempotencyStatus.Replay ? Result.Success() : Result.Failure(PricingErrors.IdempotencyConflict);
            }

            Result<byte[]> rowVersion = RowVersionParser.Parse(request.RowVersion, PricingErrors.InvalidRowVersion);
            if (rowVersion.IsFailure)
            {
                return Result.Failure(rowVersion.Error);
            }

            Vendor? vendor = await vendorRepository.GetByIdAsync(request.Id, token);
            if (vendor is null)
            {
                return Result.Failure(VendorErrors.NotFound(request.Id));
            }

            vendorRepository.SetOriginalRowVersion(vendor, rowVersion.Value);

            vendor.Archive();
            idempotency.Complete(reservation, vendor.Id, dateTimeProvider.UtcNow);
            return Result.Success();
        }

        Result result = await unitOfWork.ExecuteInTransactionAsync(StageAsync,
            VendorErrors.ConcurrencyConflict, VendorErrors.CodeAlreadyExists, cancellationToken);


        return result;
    }
}