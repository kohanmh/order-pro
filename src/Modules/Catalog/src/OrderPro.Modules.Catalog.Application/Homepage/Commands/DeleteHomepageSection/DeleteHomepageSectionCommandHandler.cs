using OrderPro.Modules.Catalog.Application.Abstractions.Identity;
using OrderPro.BuildingBlocks.Application.Idempotency;
using OrderPro.Modules.Catalog.Domain.HomepageSections;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Catalog.Application.Abstractions.Data;
using OrderPro.Modules.Catalog.Application.Abstractions.Idempotency;

namespace OrderPro.Modules.Catalog.Application.Homepage.Commands.DeleteHomepageSection;

internal sealed class DeleteHomepageSectionCommandHandler(
    IHomepageSectionCommandRepository homepageSectionRepository,
    IBusinessIdempotency<CatalogWriteModule> idempotency,
    ICatalogMutationActor actor,
    IDateTimeProvider dateTimeProvider,
    IUnitOfWork unitOfWork) : ICommandHandler<DeleteHomepageSectionCommand>
{
    public async Task<Result> Handle(DeleteHomepageSectionCommand request, CancellationToken cancellationToken)
    {
        Result<IdempotencyExecution<CatalogWriteModule, Result>> operation = CatalogOperations.DeleteHomepageSection(request, actor);
        if (operation.IsFailure)
        {
            return Result.Failure(operation.Error);
        }

        async Task<Result> StageAsync(IIdempotencyReservationScope<CatalogWriteModule> receipt, CancellationToken token)
        {
            Result<byte[]> rowVersion = RowVersionParser.Parse(request.RowVersion, HomepageSectionErrors.InvalidRowVersion);
            if (rowVersion.IsFailure)
            {
                return Result.Failure(rowVersion.Error);
            }

            HomepageSection? section = await homepageSectionRepository.GetForUpdateAsync(request.Id, token);
            if (section is null)
            {
                return Result.Failure(HomepageSectionErrors.NotFound(request.Id));
            }

            homepageSectionRepository.SetOriginalRowVersion(section, rowVersion.Value);
            homepageSectionRepository.Delete(section);
            receipt.SetResourceReference(section.Id);
            receipt.SetCompletionTime(dateTimeProvider.UtcNow);

            return Result.Success();
        }

        Result result = await unitOfWork.ExecuteInTransactionAsync(
            token => idempotency.ExecuteAsync(operation.Value, StageAsync, token),
            HomepageSectionErrors.ConcurrencyConflict, HomepageSectionErrors.ConcurrencyConflict, cancellationToken);

        return result;
    }
}
