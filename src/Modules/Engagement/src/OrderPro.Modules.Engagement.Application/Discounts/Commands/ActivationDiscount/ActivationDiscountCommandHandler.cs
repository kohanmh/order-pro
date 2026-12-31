using OrderPro.Modules.Engagement.Domain.Discounts;
using OrderPro.BuildingBlocks.Application.Idempotency;
using OrderPro.Modules.Catalog.PublicApi;
using OrderPro.Modules.Engagement.Application.Abstractions.Data;
using OrderPro.Modules.Engagement.Application.Abstractions.Idempotency;
using OrderPro.Modules.Engagement.Application.Discounts.Shared;

namespace OrderPro.Modules.Engagement.Application.Discounts.Commands.ActivationDiscount;

internal sealed class ActivationDiscountCommandHandler(
    IDiscountCommandRepository discountRepository,
    IBusinessIdempotency<EngagementWriteModule> idempotency,
    IEngagementMutationCommitter mutationCommitter,
    IDateTimeProvider dateTimeProvider,
    ICatalogProductDirectoryApi catalogApi) : ICommandHandler<ActivationDiscountCommand>
{
    public async Task<Result> Handle(ActivationDiscountCommand request, CancellationToken cancellationToken)
    {
        string fingerprint = IdempotencyFingerprint.Compute("discounts-activation", request.Id, request.IsActive);
        IdempotencyExecution<EngagementWriteModule, Result<Guid>> operation =
            EngagementIdempotencyOperations.Mutation(request.IdempotencyKey, fingerprint);
        IdempotencyInspection<Result<Guid>> replay = await idempotency.InspectAsync(operation, cancellationToken);
        if (replay.HasResult)
        {
            return replay.Result.IsSuccess ? Result.Success() : Result.Failure(replay.Result.Error);
        }

        Discount? discount = await discountRepository.GetForUpdateAsync(request.Id, cancellationToken);
        if (discount is null)
        {
            return Result.Failure(DiscountErrors.NotFound(request.Id));
        }

        if (request.IsActive && discount.Category == DiscountCategory.Volume)
        {
            Result<DiscountCatalogProducts> catalogProducts = await DiscountCatalogLookup.LoadAsync(
                catalogApi,
                VolumeTierProducts.CollectEligible(discount),
                VolumeTierProducts.CollectGifts(discount),
                VolumeTierProducts.CollectCarton(discount),
                cancellationToken);
            if (catalogProducts.IsFailure)
            {
                return Result.Failure(catalogProducts.Error);
            }

            Result ownership = DiscountProductOwnership.Validate(
                catalogProducts.Value,
                DiscountCategory.Volume,
                [.. discount.Vendors.Select(vendor => vendor.VendorId)]);
            if (ownership.IsFailure)
            {
                return ownership;
            }

            Result packaging = VolumeCartonPackaging.Validate(catalogProducts.Value);
            if (packaging.IsFailure)
            {
                return packaging;
            }
        }

        Result activation = discount.SetActive(request.IsActive);
        if (activation.IsFailure)
        {
            return activation;
        }

        EngagementMutationCommit committed = await mutationCommitter.CommitAsync(operation, discount.Id, dateTimeProvider.UtcNow,
            DiscountErrors.ConcurrencyConflict, DiscountErrors.CodeAlreadyExists, cancellationToken);
        return committed.Result.IsSuccess ? Result.Success() : Result.Failure(committed.Result.Error);
    }
}
