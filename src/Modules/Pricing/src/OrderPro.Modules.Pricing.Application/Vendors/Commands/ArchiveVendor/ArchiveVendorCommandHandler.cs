using OrderPro.BuildingBlocks.Application.Idempotency;
using OrderPro.Modules.Pricing.Domain.Vendors;
using OrderPro.Modules.Pricing.Application.Abstractions.Data;
using OrderPro.Modules.Pricing.Application.Abstractions.Idempotency;

namespace OrderPro.Modules.Pricing.Application.Vendors.Commands.ArchiveVendor;

internal sealed class ArchiveVendorCommandHandler(
    IVendorCommandRepository vendorRepository,
    IBusinessIdempotency<PricingWriteModule> idempotency,
    IDateTimeProvider dateTimeProvider,
    IUnitOfWork unitOfWork) : ICommandHandler<ArchiveVendorCommand>
{
    public async Task<Result> Handle(ArchiveVendorCommand request, CancellationToken cancellationToken)
    {
        Result<IdempotencyExecution<PricingWriteModule, Result>> operation = PricingOperations.ArchiveVendor(request);
        if (operation.IsFailure)
        {
            return Result.Failure(operation.Error);
        }

        async Task<Result> StageAsync(IIdempotencyReservationScope<PricingWriteModule> receipt, CancellationToken token)
        {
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
            receipt.SetResourceReference(vendor.Id);
            receipt.SetCompletionTime(dateTimeProvider.UtcNow);
            return Result.Success();
        }

        Result result = await unitOfWork.ExecuteInTransactionAsync(
            token => idempotency.ExecuteAsync(operation.Value, StageAsync, token),
            VendorErrors.ConcurrencyConflict, VendorErrors.CodeAlreadyExists, cancellationToken);

        return result;
    }
}