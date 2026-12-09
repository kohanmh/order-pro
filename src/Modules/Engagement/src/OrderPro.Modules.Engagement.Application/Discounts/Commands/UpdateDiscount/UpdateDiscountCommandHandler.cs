using OrderPro.Modules.Engagement.Domain.Discounts;
using OrderPro.Modules.Engagement.Domain.PushCampaigns.CampaignMutationReceipts;
using System.Text.Json;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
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
    IDateTimeProvider dateTimeProvider,
    IUnitOfWork unitOfWork,
    ICatalogApi catalogApi) : ICommandHandler<UpdateDiscountCommand>
{
    public async Task<Result> Handle(UpdateDiscountCommand request, CancellationToken cancellationToken)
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

        Result ownership = await DiscountProductOwnership.ValidateAsync(
            catalogApi,
            category,
            productIds,
            request.VendorIds,
            cancellationToken);
        if (ownership.IsFailure)
        {
            return Result.Failure(ownership.Error);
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
            request.OutsourceProductDiscountGroupId);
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
            productIds,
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

        Result tiers = CreateDiscountCommandHandler.ReplaceTiers(discount, request.Tiers, unit);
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

        return Result.Success();
    }
}
