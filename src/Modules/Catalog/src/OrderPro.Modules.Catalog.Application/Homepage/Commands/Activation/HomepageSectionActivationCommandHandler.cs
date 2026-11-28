using OrderPro.Modules.Catalog.Domain;
using OrderPro.Modules.Catalog.Domain.CatalogMutationReceipts;
using OrderPro.Modules.Catalog.Domain.HomepageSections;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Catalog.Application.Abstractions.Data;
using OrderPro.Modules.Catalog.Application.Abstractions.Idempotency;

namespace OrderPro.Modules.Catalog.Application.Homepage.Commands.Activation;

internal sealed class HomepageSectionActivationCommandHandler(
    IHomepageSectionRepository homepageSectionRepository,
    ICatalogMutationReceiptRepository receiptRepository,
    IDateTimeProvider dateTimeProvider,
    IUnitOfWork unitOfWork) : ICommandHandler<HomepageSectionActivationCommand>
{
    public async Task<Result> Handle(
        HomepageSectionActivationCommand request,
        CancellationToken cancellationToken)
    {
        string fingerprint = IdempotencyFingerprint.Compute(
            "homepage-section-activation",
            request.Id,
            request.IsActive);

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

        HomepageSection? section = await homepageSectionRepository.GetAsync(request.Id, cancellationToken);
        if (section is null)
        {
            return Result.Failure(HomepageSectionErrors.NotFound(request.Id));
        }

        Result activation = section.SetActive(request.IsActive, dateTimeProvider.UtcNow);
        if (activation.IsFailure)
        {
            return activation;
        }

        receiptRepository.Insert(CatalogMutationReceipt.Create(
            request.IdempotencyKey.Trim(),
            fingerprint,
            section.Id,
            dateTimeProvider.UtcNow));

        return await unitOfWork.SaveAsync(
            HomepageSectionErrors.ConcurrencyConflict,
            CatalogErrors.IdempotencyConflict,
            cancellationToken);
    }
}
