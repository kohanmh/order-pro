using OrderPro.Modules.Catalog.Domain.CatalogMutationReceipts;
using OrderPro.Modules.Catalog.Domain.TaxRates;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Catalog.Application.Abstractions.Data;
using OrderPro.Modules.Catalog.Application.Abstractions.Idempotency;

namespace OrderPro.Modules.Catalog.Application.TaxRates.Commands.CreateTaxRate;

internal sealed class CreateTaxRateCommandHandler(
    ITaxRateRepository taxRateRepository,
    ICatalogMutationReceiptRepository receiptRepository,
    IDateTimeProvider dateTimeProvider,
    IUnitOfWork unitOfWork) : ICommandHandler<CreateTaxRateCommand, Guid>
{
    public async Task<Result<Guid>> Handle(CreateTaxRateCommand request, CancellationToken cancellationToken)
    {
        string fingerprint = IdempotencyFingerprint.Compute(
            request.Name,
            request.Percent,
            request.IsDefault,
            request.IsActive);

        IdempotencyDecision replay = await IdempotencyGuard.EvaluateAsync(
            receiptRepository,
            request.IdempotencyKey,
            fingerprint,
            cancellationToken);

        if (replay.Error is not null)
        {
            return Result.Failure<Guid>(replay.Error);
        }

        if (replay.ShouldReplay)
        {
            return replay.ResourceId;
        }

        Result<TaxRate> createResult = TaxRate.Create(
            request.Name,
            request.Percent,
            request.IsDefault,
            dateTimeProvider.UtcNow);

        if (createResult.IsFailure)
        {
            return Result.Failure<Guid>(createResult.Error);
        }

        TaxRate taxRate = createResult.Value;
        Result updateResult = taxRate.Update(request.Name, request.Percent, request.IsDefault, request.IsActive);
        if (updateResult.IsFailure)
        {
            return Result.Failure<Guid>(updateResult.Error);
        }

        if (await taxRateRepository.IsNameTakenAsync(taxRate.Name, null, cancellationToken))
        {
            return Result.Failure<Guid>(TaxRateErrors.NameAlreadyExists);
        }

        if (taxRate.IsActive && taxRate.IsDefault
            && await taxRateRepository.HasActiveDefaultAsync(null, cancellationToken))
        {
            return Result.Failure<Guid>(TaxRateErrors.DefaultAlreadyExists);
        }

        taxRateRepository.Insert(taxRate);
        receiptRepository.Insert(CatalogMutationReceipt.Create(
            request.IdempotencyKey.Trim(),
            fingerprint,
            taxRate.Id,
            dateTimeProvider.UtcNow));

        Result saveResult = await unitOfWork.SaveAsync(
            TaxRateErrors.ConcurrencyConflict,
            TaxRateErrors.NameAlreadyExists,
            cancellationToken);

        return saveResult.IsFailure ? Result.Failure<Guid>(saveResult.Error) : taxRate.Id;
    }
}
