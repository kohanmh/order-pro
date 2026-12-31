using OrderPro.Modules.Catalog.Application.Abstractions.Identity;
using OrderPro.BuildingBlocks.Application.Idempotency;
using OrderPro.Modules.Catalog.Domain.TaxRates;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Catalog.Application.Abstractions.Data;
using OrderPro.Modules.Catalog.Application.Abstractions.Idempotency;

namespace OrderPro.Modules.Catalog.Application.TaxRates.Commands.ArchiveTaxRate;

internal sealed class ArchiveTaxRateCommandHandler(
    ITaxRateCommandRepository taxRateRepository,
    IBusinessIdempotency<CatalogWriteModule> idempotency,
    ICatalogMutationActor actor,
    IDateTimeProvider dateTimeProvider,
    IUnitOfWork unitOfWork) : ICommandHandler<ArchiveTaxRateCommand>
{
    public async Task<Result> Handle(ArchiveTaxRateCommand request, CancellationToken cancellationToken)
    {
        Result<IdempotencyExecution<CatalogWriteModule, Result>> operation = CatalogOperations.ArchiveTaxRate(request, actor);
        if (operation.IsFailure)
        {
            return Result.Failure(operation.Error);
        }

        async Task<Result> StageAsync(IIdempotencyReservationScope<CatalogWriteModule> receipt, CancellationToken token)
        {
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
            taxRate.Archive();
            receipt.SetResourceReference(taxRate.Id);
            receipt.SetCompletionTime(dateTimeProvider.UtcNow);

            return Result.Success();
        }

        Result result = await unitOfWork.ExecuteInTransactionAsync(
            token => idempotency.ExecuteAsync(operation.Value, StageAsync, token),
            TaxRateErrors.ConcurrencyConflict, TaxRateErrors.NameAlreadyExists, cancellationToken);

        return result;
    }
}
