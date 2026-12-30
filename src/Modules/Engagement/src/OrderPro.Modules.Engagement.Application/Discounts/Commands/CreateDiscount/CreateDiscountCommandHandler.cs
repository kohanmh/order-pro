using OrderPro.Modules.Engagement.Domain.Discounts;
using OrderPro.Modules.Engagement.Domain.Discounts.DiscountTiers;
using OrderPro.Modules.Engagement.Domain.PushCampaigns.CampaignMutationReceipts;
using System.Text.Json;
using OrderPro.BuildingBlocks.Application.Storage;
using OrderPro.Modules.Catalog.PublicApi;
using OrderPro.Modules.Engagement.Application.Abstractions.Data;
using OrderPro.Modules.Engagement.Application.Abstractions.Discounts;
using OrderPro.Modules.Engagement.Application.Abstractions.Idempotency;
using OrderPro.Modules.Engagement.Application.Abstractions.Targeting;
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
        if (Enum.TryParse(request.Category, true, out DiscountCategory previewCategory)
            && previewCategory == DiscountCategory.Volume)
        {
            productIds = VolumeTierProducts.Collect(request.Tiers);
            productRequirements = [.. productIds.Select(id => new DiscountProductRequirementInput(id, 0))];
        }
        if (!Enum.TryParse(request.Category, true, out DiscountCategory category)
            || !Enum.TryParse(request.ValueKind, true, out PromotionValueKind valueKind))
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

        Result<DiscountCatalogProducts> catalogProducts = await DiscountCatalogLookup.LoadAsync(
            catalogApi,
            category == DiscountCategory.Volume
                ? VolumeTierProducts.CollectEligible(request.Tiers)
                : productIds,
            category == DiscountCategory.Volume
                ? VolumeTierProducts.CollectGifts(request.Tiers)
                : [],
            category == DiscountCategory.Volume
                ? VolumeTierProducts.CollectCarton(request.Tiers)
                : [],
            cancellationToken);
        if (catalogProducts.IsFailure)
        {
            return Result.Failure<Guid>(catalogProducts.Error);
        }

        Result ownership = DiscountProductOwnership.Validate(
            catalogProducts.Value,
            category,
            request.VendorIds);
        if (ownership.IsFailure)
        {
            return Result.Failure<Guid>(ownership.Error);
        }

        if (category == DiscountCategory.Volume)
        {
            Result packaging = VolumeCartonPackaging.Validate(catalogProducts.Value);
            if (packaging.IsFailure)
            {
                return Result.Failure<Guid>(packaging.Error);
            }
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
        discount.ConfigurePaymentMethod(request.PaymentMethodId);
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

        Result activation = discount.SetActive(false);
        if (activation.IsFailure)
        {
            return Result.Failure<Guid>(activation.Error);
        }

        Result targets = CanonicalTargeting.Apply(
            discount,
            category == DiscountCategory.Volume ? [] : productIds,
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

        Result tiers = ReplaceTiers(discount, request.Tiers);
        if (tiers.IsFailure)
        {
            return Result.Failure<Guid>(tiers.Error);
        }

        Result ready = discount.SetActive(request.IsActive);
        if (ready.IsFailure)
        {
            return Result.Failure<Guid>(ready.Error);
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
        IReadOnlyList<DiscountTierInput>? tiers)
    {
        if (tiers is null)
        {
            return discount.IsActive
                ? discount.EnsureVolumeSchemeReady()
                : Result.Success();
        }

        if (discount.Category == DiscountCategory.Volume && tiers.Count == 0)
        {
            return Result.Failure(DiscountErrors.InvalidTier);
        }

        var created = new List<DiscountTier>();
        foreach (DiscountTierInput tier in tiers)
        {
            Result<DiscountTier> value = CreateTier(discount.Id, tier, discount.Category);
            if (value.IsFailure)
            {
                return Result.Failure(value.Error);
            }

            created.Add(value.Value);
        }

        if (discount.Category == DiscountCategory.Volume
            && created.Any(tier => tier.Products.Count == 0))
        {
            return Result.Failure(DiscountErrors.InvalidTargeting);
        }

        return discount.ReplaceTiers(created);
    }

    private static Result<DiscountTier> CreateTier(
        Guid discountId,
        DiscountTierInput tier,
        DiscountCategory category)
    {
        if (category != DiscountCategory.Volume
            || tier.TierOrder is not int tierOrder
            || tierOrder <= 0)
        {
            return Result.Failure<DiscountTier>(DiscountErrors.InvalidTier);
        }

        if (!string.IsNullOrWhiteSpace(tier.CalculationBasis)
            && tier.Products is not { Count: > 0 })
        {
            return Result.Failure<DiscountTier>(DiscountErrors.LegacyTierContractRejected);
        }

        if (!DiscountTierInputRules.TryReadProducts(tier, out IReadOnlyList<DiscountTierProductCondition> products)
            || !VolumeTierRewardKinds.TryParse(tier.RewardKind, out VolumeTierRewardKind rewardKind)
            || !VolumeRewardScopes.TryParse(tier.RewardScope, out VolumeRewardScope rewardScope)
            || !DiscountQuantityText.TryParse(tier.MinQuantity ?? tier.MinValue, carton: false, out decimal? minQuantityValue)
            || !DiscountQuantityText.TryParse(tier.MaxQuantity ?? tier.MaxValue, carton: false, out decimal? maxQuantityValue)
            || !DiscountQuantityText.TryParse(tier.MinCartons, carton: true, out decimal? minCartons)
            || !DiscountQuantityText.TryParse(tier.MaxCartons, carton: true, out decimal? maxCartons)
            || !DiscountQuantityText.TryParse(tier.MinAmount, carton: false, out decimal? minAmountValue)
            || !DiscountQuantityText.TryParse(tier.MaxAmount, carton: false, out decimal? maxAmountValue))
        {
            return Result.Failure<DiscountTier>(DiscountErrors.InvalidTier);
        }

        int? minQuantity = ToWhole(minQuantityValue);
        int? maxQuantity = ToWhole(maxQuantityValue);
        long? minAmount = ToAmount(minAmountValue);
        long? maxAmount = ToAmount(maxAmountValue);
        if (minQuantityValue is not null && minQuantity is null
            || maxQuantityValue is not null && maxQuantity is null
            || minAmountValue is not null && minAmount is null
            || maxAmountValue is not null && maxAmount is null)
        {
            return Result.Failure<DiscountTier>(DiscountErrors.QuantityMustBeWhole);
        }

        IReadOnlyList<DiscountTierGiftOption> options = [];
        if (rewardKind == VolumeTierRewardKind.GiftChoice)
        {
            var createdOptions = new List<DiscountTierGiftOption>();
            int sort = 0;
            foreach (DiscountTierGiftOptionInput option in tier.GiftOptions ?? [])
            {
                Result<DiscountTierGiftOption> created = DiscountTierGiftOption.Create(
                    Guid.NewGuid(),
                    sort,
                    (option.Items ?? [])
                        .Select(item => (item.ProductId, item.Quantity, item.Unit))
                        .ToArray(),
                    option.Title);
                if (created.IsFailure)
                {
                    return Result.Failure<DiscountTier>(created.Error);
                }

                createdOptions.Add(created.Value);
                sort++;
            }

            options = createdOptions;
        }

        return DiscountTier.Create(
            discountId,
            tierOrder,
            rewardKind,
            rewardKind == VolumeTierRewardKind.Percent ? tier.Percent : null,
            rewardKind == VolumeTierRewardKind.FixedAmount ? tier.FixedAmount : null,
            rewardKind == VolumeTierRewardKind.GiftChoice ? options : [],
            products,
            minQuantity,
            maxQuantity,
            minCartons,
            maxCartons,
            minAmount,
            maxAmount,
            tier.MinDistinctProducts,
            tier.MaxDistinctProducts,
            rewardScope);
    }

    private static int? ToWhole(decimal? value) =>
        value is decimal parsed && parsed == decimal.Truncate(parsed) && parsed <= int.MaxValue
            ? (int)parsed
            : null;

    private static long? ToAmount(decimal? value) =>
        value is decimal parsed && parsed == decimal.Truncate(parsed) && parsed <= long.MaxValue
            ? (long)parsed
            : null;
}
