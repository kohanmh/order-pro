using System.Text.Json;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Engagement.Application.Abstractions.Data;
using OrderPro.Modules.Engagement.Application.Abstractions.Idempotency;
using OrderPro.Modules.Engagement.Application.Abstractions.Targeting;
using OrderPro.Modules.Engagement.Application.Discounts.Commands.CreateDiscount;
using OrderPro.Modules.Engagement.Domain;
using OrderPro.Modules.Engagement.Domain.Campaigns;
using OrderPro.Modules.Engagement.Domain.Discounts;

namespace OrderPro.Modules.Engagement.Application.Discounts.Commands.UpdateDiscount;

internal sealed class UpdateDiscountCommandHandler(
    IDiscountRepository discountRepository,
    ICampaignMutationReceiptRepository receiptRepository,
    IDateTimeProvider dateTimeProvider,
    IUnitOfWork unitOfWork) : ICommandHandler<UpdateDiscountCommand>
{
    public async Task<Result> Handle(UpdateDiscountCommand request, CancellationToken cancellationToken)
    {
        if (!Enum.TryParse(request.Category, true, out DiscountCategory category)
            || !Enum.TryParse(request.ValueKind, true, out PromotionValueKind valueKind)
            || !Enum.TryParse(request.QuantityUnit, true, out DiscountQuantityUnit unit))
        {
            return Result.Failure(DiscountErrors.InvalidScheme);
        }

        Result configuration = DiscountConfigurationPolicy.Validate(
            category,
            request.PaymentMethodId,
            request.MaximumDiscountedQuantity);
        if (configuration.IsFailure)
        {
            return Result.Failure(configuration.Error);
        }

        string fingerprint = IdempotencyFingerprint.Compute(
            request.Id,
            request.Name,
            request.Code,
            category,
            valueKind,
            request.Value,
            request.MinimumCartAmount,
            request.MaximumDiscountAmount,
            request.MinimumQuantity,
            request.IsExclusive,
            request.RequiresCode,
            request.Priority,
            request.UsageLimit,
            request.MaximumDiscountedQuantity,
            unit,
            request.PaymentMethodId,
            request.StartsAtUtc,
            request.EndsAtUtc,
            CanonicalTargeting.Fingerprint(
                request.ProductIds,
                request.CategoryIds,
                request.CustomerIds,
                request.CustomerCategoryIds,
                request.StoreCategoryIds,
                request.VendorIds),
            JsonSerializer.Serialize(request.Tiers ?? []),
            request.IsActive,
            request.RowVersion,
            request.OutsourceId,
            request.OutsourceProductDiscountGroupId);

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

        Result<byte[]> rowVersion = RowVersionParser.Parse(request.RowVersion, EngagementErrors.InvalidRowVersion);
        if (rowVersion.IsFailure)
        {
            return Result.Failure(rowVersion.Error);
        }

        Discount? discount = await discountRepository.GetForUpdateAsync(request.Id, cancellationToken);
        if (discount is null)
        {
            return Result.Failure(DiscountErrors.NotFound(request.Id));
        }

        discountRepository.SetOriginalRowVersion(discount, rowVersion.Value);

        Result configured = discount.Configure(
            request.Name,
            request.Code,
            category,
            valueKind,
            request.Value,
            request.MinimumCartAmount,
            request.MaximumDiscountAmount,
            request.MinimumQuantity,
            request.IsExclusive,
            request.RequiresCode,
            request.Priority,
            request.UsageLimit,
            request.StartsAtUtc,
            request.EndsAtUtc,
            request.IsActive);
        if (configured.IsFailure)
        {
            return configured;
        }

        discount.ConfigureMethodAndUnit(request.PaymentMethodId, unit);
        Result outsource = discount.SetOutsourceKeys(request.OutsourceId, request.OutsourceProductDiscountGroupId);
        if (outsource.IsFailure)
        {
            return outsource;
        }

        Result capacity = discount.ConfigureCapacity(request.MaximumDiscountedQuantity);
        if (capacity.IsFailure)
        {
            return capacity;
        }

        Result targets = CanonicalTargeting.Apply(
            discount,
            request.ProductIds,
            request.CategoryIds,
            request.CustomerIds,
            request.CustomerCategoryIds,
            request.StoreCategoryIds,
            request.VendorIds);
        if (targets.IsFailure)
        {
            return targets;
        }

        Result tiers = CreateDiscountCommandHandler.ReplaceTiers(discount, request.Tiers);
        if (tiers.IsFailure)
        {
            return tiers;
        }

        if (await discountRepository.IsCodeTakenAsync(discount.Code, discount.Id, cancellationToken))
        {
            return Result.Failure(DiscountErrors.CodeAlreadyExists);
        }

        Result receipt = MutationReceiptWriter.Insert(
            receiptRepository,
            request.IdempotencyKey,
            fingerprint,
            discount.Id,
            "discount-update",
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
