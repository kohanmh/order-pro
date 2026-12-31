using OrderPro.Modules.Catalog.Application.Abstractions.Identity;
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
    IBusinessIdempotency<CatalogWriteModule> idempotency,
    ICatalogMutationActor actor,
    IDateTimeProvider dateTimeProvider,
    IUnitOfWork unitOfWork) : ICommandHandler<CreateTaxRateCommand, Guid>
{
    public async Task<Result<Guid>> Handle(CreateTaxRateCommand request, CancellationToken cancellationToken)
    {
        Result<IdempotencyExecution<CatalogWriteModule, Result<Guid>>> operation = CatalogOperations.CreateTaxRate(request, actor);
        if (operation.IsFailure)
        {
            return Result.Failure<Guid>(operation.Error);
        }

        async Task<Result<Guid>> StageAsync(IIdempotencyReservationScope<CatalogWriteModule> receipt, CancellationToken token)
        {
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
            receipt.SetCompletionTime(dateTimeProvider.UtcNow);

            return Result.Success(taxRate.Id);
        }

        Result result = await unitOfWork.ExecuteInTransactionAsync(
            async token => await idempotency.ExecuteAsync(operation.Value, StageAsync, token),
            TaxRateErrors.ConcurrencyConflict, TaxRateErrors.NameAlreadyExists, cancellationToken);

        return result.IsFailure ? Result.Failure<Guid>(result.Error) : (Result<Guid>)result;
    }
}
