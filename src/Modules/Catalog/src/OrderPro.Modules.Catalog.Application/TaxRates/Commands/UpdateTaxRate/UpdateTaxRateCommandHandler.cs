using OrderPro.Modules.Catalog.Domain.CatalogMutationReceipts;
using OrderPro.Modules.Catalog.Domain.TaxRates;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Catalog.Application.Abstractions.Data;
using OrderPro.Modules.Catalog.Application.Abstractions.Idempotency;

namespace OrderPro.Modules.Catalog.Application.TaxRates.Commands.UpdateTaxRate;

internal sealed class UpdateTaxRateCommandHandler(
    ITaxRateRepository taxRateRepository,
    ICatalogMutationReceiptRepository receiptRepository,
    IDateTimeProvider dateTimeProvider,
    IUnitOfWork unitOfWork) : ICommandHandler<UpdateTaxRateCommand>
{
    public async Task<Result> Handle(UpdateTaxRateCommand request, CancellationToken cancellationToken)
    {
        string fingerprint = IdempotencyFingerprint.Compute(
            request.Id,
            request.Name,
            request.Percent,
            request.IsDefault,
            request.IsActive,
            request.RowVersion);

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

        Result updateResult = taxRate.Update(request.Name, request.Percent, request.IsDefault, request.IsActive);
        if (updateResult.IsFailure)
        {
            return updateResult;
        }

        if (await taxRateRepository.IsNameTakenAsync(taxRate.Name, taxRate.Id, cancellationToken))
        {
            return Result.Failure(TaxRateErrors.NameAlreadyExists);
        }

        if (taxRate.IsActive && taxRate.IsDefault
            && await taxRateRepository.HasActiveDefaultAsync(taxRate.Id, cancellationToken))
        {
            return Result.Failure(TaxRateErrors.DefaultAlreadyExists);
        }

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
