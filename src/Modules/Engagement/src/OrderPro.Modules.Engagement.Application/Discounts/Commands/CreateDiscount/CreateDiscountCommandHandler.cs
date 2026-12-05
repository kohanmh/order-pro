using OrderPro.Modules.Engagement.Domain.Discounts;
using OrderPro.Modules.Engagement.Domain.Discounts.DiscountTiers;
using OrderPro.Modules.Engagement.Domain.PushCampaigns.CampaignMutationReceipts;
using System.Text.Json;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Engagement.Application.Abstractions.Data;
using OrderPro.Modules.Engagement.Application.Abstractions.Idempotency;
using OrderPro.Modules.Engagement.Application.Abstractions.Targeting;
using OrderPro.Modules.Engagement.Application.Discounts.Shared;

namespace OrderPro.Modules.Engagement.Application.Discounts.Commands.CreateDiscount;

internal sealed class CreateDiscountCommandHandler(
    IDiscountRepository discountRepository,
    ICampaignMutationReceiptRepository receiptRepository,
    IDateTimeProvider dateTimeProvider,
    IUnitOfWork unitOfWork) : ICommandHandler<CreateDiscountCommand, Guid>
{
    public async Task<Result<Guid>> Handle(CreateDiscountCommand request, CancellationToken cancellationToken)
    {
        IReadOnlyList<DiscountProductRequirementInput> productRequirements =
            DiscountProductRequirementInputs.Resolve(
                request.ProductIds,
                request.ProductRequirements);
        Guid[] productIds = [.. productRequirements.Select(x => x.ProductId)];
        if (!Enum.TryParse(request.Category, true, out DiscountCategory category)
            || !Enum.TryParse(request.ValueKind, true, out PromotionValueKind valueKind)
            || !DiscountQuantityUnits.TryParse(request.QuantityUnit, out DiscountQuantityUnit unit))
        {
            return Result.Failure<Guid>(DiscountErrors.InvalidScheme);
        }

        Result configuration = DiscountConfigurationPolicy.Validate(
            category,
            request.PaymentMethodId,
            request.MaximumDiscountedQuantity);
        if (configuration.IsFailure)
        {
            return Result.Failure<Guid>(configuration.Error);
        }

        string fingerprint = IdempotencyFingerprint.Compute(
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
                productIds,
                request.CategoryIds,
                request.CustomerIds,
                request.CustomerCategoryIds,
                request.StoreCategoryIds,
                request.VendorIds),
            JsonSerializer.Serialize(productRequirements.OrderBy(x => x.ProductId)),
            JsonSerializer.Serialize(request.Tiers ?? []),
            request.IsActive,
            request.OutsourceId,
            request.OutsourceProductDiscountGroupId);

        IdempotencyDecision replay = await IdempotencyGuard.EvaluateAsync(
            receiptRepository,
            request.IdempotencyKey,
            fingerprint,
            cancellationToken);
        if (replay.Error is not null)
        {
            return Result.Failure<Guid>(replay.Error);
        }

        if (replay.ShouldReplay)
        {
            return replay.ResourceId;
        }

        Result<Discount> created = Discount.Create(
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
            dateTimeProvider.UtcNow);
        if (created.IsFailure)
        {
            return Result.Failure<Guid>(created.Error);
        }

        Discount discount = created.Value;
        discount.ConfigureMethodAndUnit(request.PaymentMethodId, unit);
        Result outsource = discount.SetOutsourceKeys(request.OutsourceId, request.OutsourceProductDiscountGroupId);
        if (outsource.IsFailure)
        {
            return Result.Failure<Guid>(outsource.Error);
        }

        Result capacity = discount.ConfigureCapacity(request.MaximumDiscountedQuantity);
        if (capacity.IsFailure)
        {
            return Result.Failure<Guid>(capacity.Error);
        }

        discount.SetActive(request.IsActive);

        Result targets = CanonicalTargeting.Apply(
            discount,
            productIds,
            request.CategoryIds,
            request.CustomerIds,
            request.CustomerCategoryIds,
            request.StoreCategoryIds,
            request.VendorIds);
        if (targets.IsFailure)
        {
            return Result.Failure<Guid>(targets.Error);
        }

        Result productQuantities = discount.ConfigureProductQuantities(
            productRequirements.ToDictionary(x => x.ProductId, x => x.Quantity));
        if (productQuantities.IsFailure)
        {
            return Result.Failure<Guid>(productQuantities.Error);
        }

        Result tiers = ReplaceTiers(discount, request.Tiers, unit);
        if (tiers.IsFailure)
        {
            return Result.Failure<Guid>(tiers.Error);
        }

        if (await discountRepository.IsCodeTakenAsync(discount.Code, null, cancellationToken))
        {
            return Result.Failure<Guid>(DiscountErrors.CodeAlreadyExists);
        }

        Result receipt = MutationReceiptWriter.Insert(
            receiptRepository,
            request.IdempotencyKey,
            fingerprint,
            discount.Id,
            "discount-create",
            dateTimeProvider.UtcNow);
        if (receipt.IsFailure)
        {
            return Result.Failure<Guid>(receipt.Error);
        }

        discountRepository.Insert(discount);
        Result saveResult = await unitOfWork.SaveAsync(
            DiscountErrors.ConcurrencyConflict,
            DiscountErrors.CodeAlreadyExists,
            cancellationToken);
        return saveResult.IsFailure ? Result.Failure<Guid>(saveResult.Error) : discount.Id;
    }

    internal static Result ReplaceTiers(
        Discount discount,
        IReadOnlyList<DiscountTierInput>? tiers,
        DiscountQuantityUnit unit)
    {
        if (tiers is null)
        {
            return Result.Success();
        }

        var created = new List<DiscountTier>();
        foreach (DiscountTierInput tier in tiers)
        {
            Result<DiscountTier> value = unit == DiscountQuantityUnit.Carton
                ? CreateCartonTier(discount.Id, tier)
                : CreatePieceTier(discount.Id, tier);
            if (value.IsFailure)
            {
                return Result.Failure(value.Error);
            }

            created.Add(value.Value);
        }

        return discount.ReplaceTiers(created);
    }

    private static Result<DiscountTier> CreatePieceTier(Guid discountId, DiscountTierInput tier)
    {
        // Piece tiers keep the integer contract; fraction text belongs to carton tiers only.
        if (!string.IsNullOrWhiteSpace(tier.MinQuantityFraction)
            || !string.IsNullOrWhiteSpace(tier.MaxQuantityFraction))
        {
            return Result.Failure<DiscountTier>(DiscountErrors.InvalidTier);
        }

        return DiscountTier.Create(
            discountId,
            tier.MinQuantity,
            tier.MaxQuantity,
            tier.MinAmount,
            tier.MaxAmount,
            tier.Value);
    }

    private static Result<DiscountTier> CreateCartonTier(Guid discountId, DiscountTierInput tier)
    {
        // Carton bounds are exact fractions; stale integer bounds are rejected instead
        // of being silently mixed with the fractional ones.
        if (tier.MinQuantity != 0 || tier.MaxQuantity != 0)
        {
            return Result.Failure<DiscountTier>(DiscountErrors.InvalidTier);
        }

        FractionQuantity? min = null;
        if (!string.IsNullOrWhiteSpace(tier.MinQuantityFraction))
        {
            if (!FractionQuantity.TryParse(tier.MinQuantityFraction, out FractionQuantity parsedMin))
            {
                return Result.Failure<DiscountTier>(DiscountErrors.InvalidTier);
            }

            min = parsedMin;
        }

        FractionQuantity? max = null;
        if (!string.IsNullOrWhiteSpace(tier.MaxQuantityFraction))
        {
            if (!FractionQuantity.TryParse(tier.MaxQuantityFraction, out FractionQuantity parsedMax))
            {
                return Result.Failure<DiscountTier>(DiscountErrors.InvalidTier);
            }

            max = parsedMax;
        }

        return DiscountTier.CreateCarton(
            discountId,
            min,
            max,
            tier.MinAmount,
            tier.MaxAmount,
            tier.Value);
    }
}
