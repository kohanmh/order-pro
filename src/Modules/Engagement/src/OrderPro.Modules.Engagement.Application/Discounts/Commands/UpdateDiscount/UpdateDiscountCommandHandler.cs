using OrderPro.Modules.Engagement.Domain.Discounts;
using OrderPro.Modules.Engagement.Domain.PushCampaigns.CampaignMutationReceipts;
using System.Text.Json;
using OrderPro.BuildingBlocks.Application.Storage;
using OrderPro.Modules.Catalog.PublicApi;
using OrderPro.Modules.Engagement.Application.Abstractions.Data;
using OrderPro.Modules.Engagement.Application.Abstractions.Discounts;
using OrderPro.Modules.Engagement.Application.Abstractions.Idempotency;
using OrderPro.Modules.Engagement.Application.Abstractions.Targeting;
using OrderPro.Modules.Engagement.Application.Discounts.Commands.CreateDiscount;
using OrderPro.Modules.Engagement.Application.Discounts.Shared;

namespace OrderPro.Modules.Engagement.Application.Discounts.Commands.UpdateDiscount;

internal sealed class UpdateDiscountCommandHandler(
    IDiscountRepository discountRepository,
    IDiscountAdminPersistence discountAdminPersistence,
    ICampaignMutationReceiptRepository receiptRepository,
    IStorageProvider storage,
    IDateTimeProvider dateTimeProvider,
    IUnitOfWork unitOfWork,
    ICatalogProductDirectoryApi catalogApi) : ICommandHandler<UpdateDiscountCommand>
{
    public async Task<Result> Handle(UpdateDiscountCommand request, CancellationToken cancellationToken)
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
            || !Enum.TryParse(request.ValueKind, true, out PromotionValueKind valueKind)
            || !DiscountQuantityUnits.TryParse(
                string.IsNullOrWhiteSpace(request.QuantityUnit) ? nameof(DiscountQuantityUnit.Piece) : request.QuantityUnit,
                out DiscountQuantityUnit unit))
        {
            return Result.Failure(DiscountErrors.InvalidScheme);
        }

        if (request.ComboRules is not null
            && (category != DiscountCategory.Combo
                || !request.ComboRules.IsValid(productIds.ToHashSet())
                || request.ProductIds is { } rawIds && rawIds.Distinct().Count() != rawIds.Count))
        {
            return Result.Failure(DiscountErrors.InvalidTargeting);
        }

        Result configuration = DiscountConfigurationPolicy.Validate(
            category,
            request.PaymentMethodId,
            request.MaximumDiscountedQuantity);
        if (configuration.IsFailure)
        {
            return Result.Failure(configuration.Error);
        }

        DiscountCatalogProducts? catalogProducts = null;
        if (category != DiscountCategory.Volume || request.Tiers is not null)
        {
            Result<DiscountCatalogProducts> loaded = await DiscountCatalogLookup.LoadAsync(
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
            if (loaded.IsFailure)
            {
                return Result.Failure(loaded.Error);
            }

            catalogProducts = loaded.Value;
            Result ownership = DiscountProductOwnership.Validate(
                catalogProducts,
                category,
                request.VendorIds);
            if (ownership.IsFailure)
            {
                return Result.Failure(ownership.Error);
            }

            if (category == DiscountCategory.Volume && request.Tiers is not null)
            {
                Result packaging = VolumeCartonPackaging.Validate(catalogProducts);
                if (packaging.IsFailure)
                {
                    return Result.Failure(packaging.Error);
                }
            }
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
            request.ImagePath,
            request.ClearImage);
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
        if (category == DiscountCategory.Combo && request.Value == 0
            && (request.ComboRules ?? discount.ComboRules)?.IsGiftChoice != true)
        {
            return Result.Failure(DiscountErrors.InvalidScheme);
        }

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
            category == DiscountCategory.Volume ? [] : productIds,
            request.CategoryIds,
            request.CustomerIds,
            request.CustomerCategoryIds,
            request.StoreCategoryIds,
            request.VendorIds);
        if (targets.IsFailure)
        {
            return targets;
        }

        Result productQuantities = discount.ConfigureProductQuantities(
            productRequirements.ToDictionary(x => x.ProductId, x => x.Quantity));
        if (productQuantities.IsFailure)
        {
            return productQuantities;
        }

        Result comboRules = discount.ConfigureComboRules(request.ComboRules);
        if (comboRules.IsFailure)
        {
            return Result.Failure(comboRules.Error);
        }

        Result tiers = CreateDiscountCommandHandler.ReplaceTiers(discount, request.Tiers);
        if (tiers.IsFailure)
        {
            return tiers;
        }

        if (category == DiscountCategory.Volume && request.Tiers is null)
        {
            Result<DiscountCatalogProducts> loaded = await DiscountCatalogLookup.LoadAsync(
                catalogApi,
                VolumeTierProducts.CollectEligible(discount),
                VolumeTierProducts.CollectGifts(discount),
                VolumeTierProducts.CollectCarton(discount),
                cancellationToken);
            if (loaded.IsFailure)
            {
                return Result.Failure(loaded.Error);
            }

            catalogProducts = loaded.Value;
            Result existingOwnership = DiscountProductOwnership.Validate(
                catalogProducts,
                DiscountCategory.Volume,
                request.VendorIds);
            if (existingOwnership.IsFailure)
            {
                return existingOwnership;
            }
        }

        if (discount.IsActive)
        {
            Result ready = discount.EnsureVolumeSchemeReady();
            if (ready.IsFailure)
            {
                return ready;
            }

            if (category == DiscountCategory.Volume)
            {
                if (catalogProducts is null)
                {
                    Result<DiscountCatalogProducts> loaded = await DiscountCatalogLookup.LoadAsync(
                        catalogApi,
                        VolumeTierProducts.CollectEligible(discount),
                        VolumeTierProducts.CollectGifts(discount),
                        VolumeTierProducts.CollectCarton(discount),
                        cancellationToken);
                    if (loaded.IsFailure)
                    {
                        return Result.Failure(loaded.Error);
                    }

                    catalogProducts = loaded.Value;
                }

                Result packaging = VolumeCartonPackaging.Validate(catalogProducts);
                if (packaging.IsFailure)
                {
                    return packaging;
                }
            }
        }

        string previousPath = DiscountImagePlanner.Normalize(storage, discount.ImagePath);
        string? logicalPath = previousPath.Length == 0 ? null : previousPath;
        string? tempSource = null;
        if (request.ClearImage)
        {
            logicalPath = null;
        }
        else if (!string.IsNullOrWhiteSpace(request.ImagePath)
            && !DiscountImagePlanner.SamePath(storage, request.ImagePath, discount.ImagePath))
        {
            Result<DiscountImagePlan> imagePlan = await DiscountImagePlanner.PlanAsync(
                storage,
                request.ImagePath,
                cancellationToken);
            if (imagePlan.IsFailure)
            {
                return Result.Failure(imagePlan.Error);
            }

            logicalPath = imagePlan.Value.LogicalPath;
            tempSource = imagePlan.Value.TempSource;
        }

        discount.SetImagePath(logicalPath);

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

        await using IEngagementTransaction? transaction =
            await unitOfWork.BeginTransactionAsync(cancellationToken);

        Result applied = await discountAdminPersistence.ApplyAdminUpdateAsync(discount, cancellationToken);
        if (applied.IsFailure)
        {
            return applied;
        }

        Result saved = await unitOfWork.SaveAsync(
            DiscountErrors.ConcurrencyConflict,
            DiscountErrors.CodeAlreadyExists,
            cancellationToken);
        if (saved.IsFailure)
        {
            return saved;
        }

        if (transaction is not null)
        {
            await transaction.CommitAsync(cancellationToken);
        }

        DiscountSchemeLoader.InvalidateAudienceCache();

        if (tempSource is not null)
        {
            await storage.MoveAsync(tempSource, StorageFolderKeys.Discount, cancellationToken);
        }

        string storedPath = DiscountImagePlanner.Normalize(storage, discount.ImagePath);
        if (previousPath.Length > 0 && !DiscountImagePlanner.SamePath(storage, previousPath, storedPath))
        {
            await storage.DeleteAsync(previousPath, cancellationToken);
        }

        return Result.Success();
    }
}
