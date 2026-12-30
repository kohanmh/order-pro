using OrderPro.Modules.Catalog.Application.Abstractions.Identity;
using OrderPro.Modules.Catalog.Domain;
using OrderPro.BuildingBlocks.Application.Idempotency;
using OrderPro.Modules.Catalog.Domain.TaxRates;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Catalog.Application.Abstractions.Data;
using OrderPro.Modules.Catalog.Application.Abstractions.Idempotency;

namespace OrderPro.Modules.Catalog.Application.TaxRates.Commands.CreateTaxRate;

internal sealed class CreateTaxRateCommandHandler(
    ITaxRateCommandRepository taxRateRepository,
    IBusinessIdempotencyStore<CatalogWriteModule> idempotency,
    ICatalogMutationActor actor,
    IDateTimeProvider dateTimeProvider,
    IUnitOfWork unitOfWork) : ICommandHandler<CreateTaxRateCommand, Guid>
{
    public async Task<Result<Guid>> Handle(CreateTaxRateCommand request, CancellationToken cancellationToken)
    {
        string fingerprint = CatalogIdempotency.Fingerprint(nameof(CreateTaxRateCommandHandler),
            request.Name,
            request.Percent,
            request.IsDefault,
            request.IsActive);

        Result<BusinessIdempotencyRequest> operation = CatalogIdempotency.CreateRequest(actor.GetActor(), request.IdempotencyKey, fingerprint);
        if (operation.IsFailure)
        {
            return Result.Failure<Guid>(operation.Error);
        }

        async Task<Result> StageAsync(CancellationToken token)
        {
            BusinessIdempotencyResult reservation = await idempotency.ReserveAsync(operation.Value, token);
            if (reservation.Status != BusinessIdempotencyStatus.Reserved)
            {
                return reservation is { Status: BusinessIdempotencyStatus.Replay, ResourceId: Guid resourceId }
                    ? Result.Success(resourceId)
                    : Result.Failure<Guid>(CatalogErrors.IdempotencyConflict);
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

            if (await taxRateRepository.IsNameTakenAsync(taxRate.Name, null, token))
            {
                return Result.Failure<Guid>(TaxRateErrors.NameAlreadyExists);
            }

            if (taxRate.IsActive && taxRate.IsDefault
                && await taxRateRepository.HasActiveDefaultAsync(null, token))
            {
                return Result.Failure<Guid>(TaxRateErrors.DefaultAlreadyExists);
            }

            taxRateRepository.Add(taxRate);
            idempotency.Complete(reservation, taxRate.Id, dateTimeProvider.UtcNow);

            return Result.Success(taxRate.Id);
        }

        Result result = await unitOfWork.ExecuteInTransactionAsync(StageAsync,
            TaxRateErrors.ConcurrencyConflict, TaxRateErrors.NameAlreadyExists, cancellationToken);

        return result.IsFailure ? Result.Failure<Guid>(result.Error) : (Result<Guid>)result;
    }
}
