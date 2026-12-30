using OrderPro.Modules.Catalog.Application.Abstractions.Identity;
using OrderPro.BuildingBlocks.Application.Idempotency;
using OrderPro.Modules.Catalog.Domain;
using OrderPro.Modules.Catalog.Domain.HomepageSections;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Catalog.Application.Abstractions.Data;
using OrderPro.Modules.Catalog.Application.Abstractions.Idempotency;

namespace OrderPro.Modules.Catalog.Application.Homepage.Commands.Activation;

internal sealed class HomepageSectionActivationCommandHandler(
    IHomepageSectionCommandRepository homepageSectionRepository,
    IBusinessIdempotencyStore<CatalogWriteModule> idempotency,
    ICatalogMutationActor actor,
    IDateTimeProvider dateTimeProvider,
    IUnitOfWork unitOfWork) : ICommandHandler<HomepageSectionActivationCommand>
{
    public async Task<Result> Handle(
        HomepageSectionActivationCommand request,
        CancellationToken cancellationToken)
    {
        string fingerprint = CatalogIdempotency.Fingerprint(nameof(HomepageSectionActivationCommandHandler),
            "homepage-section-activation",
            request.Id,
            request.IsActive);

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

            HomepageSection? section = await homepageSectionRepository.GetByIdAsync(request.Id, token);
            if (section is null)
            {
                return Result.Failure(HomepageSectionErrors.NotFound(request.Id));
            }

            Result activation = section.SetActive(request.IsActive, dateTimeProvider.UtcNow);
            if (activation.IsFailure)
            {
                return activation;
            }

            idempotency.Complete(reservation, section.Id, dateTimeProvider.UtcNow);

            return Result.Success();
        }

        Result result = await unitOfWork.ExecuteInTransactionAsync(StageAsync,
            HomepageSectionErrors.ConcurrencyConflict, CatalogErrors.IdempotencyConflict, cancellationToken);

        return result;
    }
}
