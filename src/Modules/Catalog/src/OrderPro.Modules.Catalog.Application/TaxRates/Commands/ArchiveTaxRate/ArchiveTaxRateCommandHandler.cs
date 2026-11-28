using OrderPro.Modules.Catalog.Domain.CatalogMutationReceipts;
using OrderPro.Modules.Catalog.Domain.TaxRates;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Catalog.Application.Abstractions.Data;
using OrderPro.Modules.Catalog.Application.Abstractions.Idempotency;

namespace OrderPro.Modules.Catalog.Application.TaxRates.Commands.ArchiveTaxRate;

internal sealed class ArchiveTaxRateCommandHandler(
    ITaxRateRepository taxRateRepository,
    ICatalogMutationReceiptRepository receiptRepository,
    IDateTimeProvider dateTimeProvider,
    IUnitOfWork unitOfWork) : ICommandHandler<ArchiveTaxRateCommand>
{
    public async Task<Result> Handle(ArchiveTaxRateCommand request, CancellationToken cancellationToken)
    {
        string fingerprint = IdempotencyFingerprint.Compute("tax-rates", request.Id);
        IdempotencyDecision replay = await IdempotencyGuard.EvaluateAsync(
            receiptRepository,
            request.IdempotencyKey,
            fingerprint,
            cancellationToken);

        if (replay.Error is not null)
        {
            return Result.Failure(replay.Error);
        }

        if (replay.ShouldReplay)
        {
            return Result.Success();
        }

        Result<byte[]> rowVersion = RowVersionParser.Parse(request.RowVersion, TaxRateErrors.InvalidRowVersion);
        if (rowVersion.IsFailure)
        {
            return Result.Failure(rowVersion.Error);
        }

        TaxRate? taxRate = await taxRateRepository.GetAsync(request.Id, cancellationToken);
        if (taxRate is null)
        {
            return Result.Failure(TaxRateErrors.NotFound(request.Id));
        }

        taxRateRepository.SetOriginalRowVersion(taxRate, rowVersion.Value);
        taxRate.Archive();
        receiptRepository.Insert(CatalogMutationReceipt.Create(
            request.IdempotencyKey.Trim(),
            fingerprint,
            taxRate.Id,
            dateTimeProvider.UtcNow));

        return await unitOfWork.SaveAsync(
            TaxRateErrors.ConcurrencyConflict,
            TaxRateErrors.NameAlreadyExists,
            cancellationToken);
    }
}
