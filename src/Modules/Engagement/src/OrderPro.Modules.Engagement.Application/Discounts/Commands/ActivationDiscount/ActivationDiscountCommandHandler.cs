using OrderPro.Modules.Engagement.Domain.Discounts;
using OrderPro.Modules.Engagement.Domain.PushCampaigns.CampaignMutationReceipts;
using OrderPro.Modules.Catalog.PublicApi;
using OrderPro.Modules.Engagement.Application.Abstractions.Data;
using OrderPro.Modules.Engagement.Application.Abstractions.Idempotency;
using OrderPro.Modules.Engagement.Application.Discounts.Shared;

namespace OrderPro.Modules.Engagement.Application.Discounts.Commands.ActivationDiscount;

internal sealed class ActivationDiscountCommandHandler(
    IDiscountRepository discountRepository,
    ICampaignMutationReceiptRepository receiptRepository,
    IDateTimeProvider dateTimeProvider,
    IUnitOfWork unitOfWork,
    ICatalogProductDirectoryApi catalogApi) : ICommandHandler<ActivationDiscountCommand>
{
    public async Task<Result> Handle(ActivationDiscountCommand request, CancellationToken cancellationToken)
    {
        string fingerprint = IdempotencyFingerprint.Compute("discounts-activation", request.Id, request.IsActive);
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

        Result receipt = MutationReceiptWriter.Insert(
            receiptRepository,
            request.IdempotencyKey,
            fingerprint,
            discount.Id,
            "discount-activation",
            dateTimeProvider.UtcNow);
        if (receipt.IsFailure)
        {
            return receipt;
        }

        return await unitOfWork.SaveAsync(
            DiscountErrors.ConcurrencyConflict,
            DiscountErrors.CodeAlreadyExists,
            cancellationToken);
    }
}
