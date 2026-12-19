using OrderPro.Modules.Engagement.Domain.Discounts;
using OrderPro.Modules.Engagement.Domain.Discounts.DiscountTiers;
using OrderPro.Modules.Engagement.Domain.PushCampaigns.CampaignMutationReceipts;
using System.Text.Json;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Storage;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Catalog.PublicApi;
using OrderPro.Modules.Engagement.Application.Abstractions.Data;
using OrderPro.Modules.Engagement.Application.Abstractions.Discounts;
using OrderPro.Modules.Engagement.Application.Abstractions.Idempotency;
using OrderPro.Modules.Engagement.Application.Abstractions.Targeting;
using OrderPro.Modules.Engagement.Application.Discounts;
using OrderPro.Modules.Engagement.Application.Discounts.Shared;

namespace OrderPro.Modules.Engagement.Application.Discounts.Commands.CreateDiscount;

internal sealed class CreateDiscountCommandHandler(
    IDiscountRepository discountRepository,
    ICampaignMutationReceiptRepository receiptRepository,
    IStorageProvider storage,
    IDateTimeProvider dateTimeProvider,
    IUnitOfWork unitOfWork,
    ICatalogApi catalogApi) : ICommandHandler<CreateDiscountCommand, Guid>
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

        if (request.ComboRules is not null
            && (category != DiscountCategory.Combo
                || !request.ComboRules.IsValid(productIds.ToHashSet())
                || request.ProductIds is { } rawIds && rawIds.Distinct().Count() != rawIds.Count))
        {
            return Result.Failure<Guid>(DiscountErrors.InvalidTargeting);
        }
        if (category == DiscountCategory.Combo && request.Value == 0
            && request.ComboRules?.IsGiftChoice != true)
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

        Result ownership = await DiscountProductOwnership.ValidateAsync(
            catalogApi,
            category,
            productIds,
            request.VendorIds,
            cancellationToken);
        if (ownership.IsFailure)
        {
            return Result.Failure<Guid>(ownership.Error);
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
            request.OutsourceProductDiscountGroupId,
            request.ImagePath);
        if (request.ComboRules is not null)
        {
            fingerprint = IdempotencyFingerprint.Compute(fingerprint, JsonSerializer.Serialize(request.ComboRules));
        }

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

        Result<DiscountImagePlan> imagePlan = await DiscountImagePlanner.PlanAsync(
            storage,
            request.ImagePath,
            cancellationToken);
        if (imagePlan.IsFailure)
        {
            return Result.Failure<Guid>(imagePlan.Error);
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

        Result comboRules = discount.ConfigureComboRules(request.ComboRules);
        if (comboRules.IsFailure)
        {
            return Result.Failure<Guid>(comboRules.Error);
        }

        Result tiers = ReplaceTiers(discount, request.Tiers, unit);
        if (tiers.IsFailure)
        {
            return Result.Failure<Guid>(tiers.Error);
        }

        discount.SetImagePath(imagePlan.Value.LogicalPath);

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
        if (saveResult.IsFailure)
        {
            return Result.Failure<Guid>(saveResult.Error);
        }

        DiscountSchemeLoader.InvalidateAudienceCache();

        if (imagePlan.Value.TempSource is not null)
        {
            await storage.MoveAsync(imagePlan.Value.TempSource, StorageFolderKeys.Discount, cancellationToken);
        }

        return discount.Id;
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

        if (discount.Category == DiscountCategory.Volume && tiers.Count == 0)
        {
            return discount.ReplaceTiers([]);
        }

        var created = new List<DiscountTier>();
        foreach (DiscountTierInput tier in tiers)
        {
            Result<DiscountTier> value = CreateTier(discount.Id, tier, unit);
            if (value.IsFailure)
            {
                return Result.Failure(value.Error);
            }

            created.Add(value.Value);
        }

        return discount.ReplaceTiers(created);
    }

    private static Result<DiscountTier> CreateTier(
        Guid discountId,
        DiscountTierInput tier,
        DiscountQuantityUnit unit)
    {
        bool carton = unit == DiscountQuantityUnit.Carton;
        if (!DiscountQuantityText.TryParse(tier.MinQuantity, carton, out decimal? min)
            || !DiscountQuantityText.TryParse(tier.MaxQuantity, carton, out decimal? max)
            || min is not decimal from
            || !VolumeTierRewardKinds.TryParse(tier.RewardKind, out VolumeTierRewardKind rewardKind))
        {
            return Result.Failure<DiscountTier>(DiscountErrors.InvalidTier);
        }

        Result scale = DiscountTier.ValidateWholeNumberBasis(unit, from, max);
        if (scale.IsFailure)
        {
            return Result.Failure<DiscountTier>(scale.Error);
        }

        if (rewardKind == VolumeTierRewardKind.GiftChoice)
        {
            var options = new List<DiscountTierGiftOption>();
            int sort = 0;
            foreach (DiscountTierGiftOptionInput option in tier.GiftOptions ?? [])
            {
                Result<DiscountTierGiftOption> created = DiscountTierGiftOption.Create(
                    Guid.NewGuid(),
                    sort,
                    (option.Items ?? [])
                        .Select(item => (item.ProductId, item.Quantity, item.Unit))
                        .ToArray());
                if (created.IsFailure)
                {
                    return Result.Failure<DiscountTier>(created.Error);
                }

                options.Add(created.Value);
                sort++;
            }

            return DiscountTier.CreateGift(discountId, from, max, options);
        }

        return rewardKind == VolumeTierRewardKind.FixedAmount
            ? DiscountTier.CreateFixed(discountId, from, max, tier.FixedAmount ?? 0)
            : DiscountTier.CreatePercent(discountId, from, max, tier.Percent ?? 0);
    }
}
