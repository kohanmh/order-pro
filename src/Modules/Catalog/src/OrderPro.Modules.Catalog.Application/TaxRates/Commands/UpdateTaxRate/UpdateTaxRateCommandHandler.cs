using OrderPro.Modules.Catalog.Application.Abstractions.Identity;
using OrderPro.Modules.Catalog.Domain;
using OrderPro.BuildingBlocks.Application.Idempotency;
using OrderPro.Modules.Catalog.Domain.TaxRates;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Catalog.Application.Abstractions.Data;
using OrderPro.Modules.Catalog.Application.Abstractions.Idempotency;

namespace OrderPro.Modules.Catalog.Application.TaxRates.Commands.UpdateTaxRate;

internal sealed class UpdateTaxRateCommandHandler(
    ITaxRateCommandRepository taxRateRepository,
    IBusinessIdempotencyStore<CatalogWriteModule> idempotency,
    ICatalogMutationActor actor,
    IDateTimeProvider dateTimeProvider,
    IUnitOfWork unitOfWork) : ICommandHandler<UpdateTaxRateCommand>
{
    public async Task<Result> Handle(UpdateTaxRateCommand request, CancellationToken cancellationToken)
    {
        string fingerprint = CatalogIdempotency.Fingerprint(nameof(UpdateTaxRateCommandHandler),
            request.Id,
            request.Name,
            request.Percent,
            request.IsDefault,
            request.IsActive,
            request.RowVersion);

        Result<BusinessIdempotencyRequest> operation = CatalogIdempotency.CreateRequest(actor.GetActor(), request.IdempotencyKey, fingerprint);
        if (operation.IsFailure)
        {
            return Result.Failure(operation.Error);
        }

        async Task<Result> StageAsync(CancellationToken token)
        {
            BusinessIdempotencyResult reservation = await idempotency.ReserveAsync(operation.Value, token);
            if (reservation.Status != BusinessIdempotencyStatus.Reserved)
            {
                return reservation is { Status: BusinessIdempotencyStatus.Replay, ResourceId: not null }
                    ? Result.Success()
                    : Result.Failure(CatalogErrors.IdempotencyConflict);
            }

            Result<byte[]> rowVersion = RowVersionParser.Parse(request.RowVersion, TaxRateErrors.InvalidRowVersion);
            if (rowVersion.IsFailure)
            {
                return Result.Failure(rowVersion.Error);
            }

            TaxRate? taxRate = await taxRateRepository.GetByIdAsync(request.Id, token);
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

            if (await taxRateRepository.IsNameTakenAsync(taxRate.Name, taxRate.Id, token))
            {
                return Result.Failure(TaxRateErrors.NameAlreadyExists);
            }

            if (taxRate.IsActive && taxRate.IsDefault
                && await taxRateRepository.HasActiveDefaultAsync(taxRate.Id, token))
            {
                return Result.Failure(TaxRateErrors.DefaultAlreadyExists);
            }

            idempotency.Complete(reservation, taxRate.Id, dateTimeProvider.UtcNow);

            return Result.Success();
        }

        Result result = await unitOfWork.ExecuteInTransactionAsync(StageAsync,
            TaxRateErrors.ConcurrencyConflict, TaxRateErrors.NameAlreadyExists, cancellationToken);

        return result;
    }
}
