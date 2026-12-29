using System.Data.Common;
using System.Diagnostics;
using Microsoft.Extensions.Logging;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Catalog.PublicApi;
using OrderPro.Modules.Customers.PublicApi;
using OrderPro.Modules.Engagement.Application.Abstractions.Catalog;
using OrderPro.Modules.Engagement.Application.Abstractions.Discounts;
using OrderPro.Modules.Engagement.Application.Promotions.Queries.GetMobilePromotions;
using OrderPro.Modules.Engagement.Application.Promotions.Queries.Shared;
using OrderPro.Modules.Engagement.Application.Promotions.Queries.GetPromotions;
using OrderPro.Modules.Engagement.Domain.Discounts;
using OrderPro.Modules.Ordering.PublicApi;
using OrderPro.Modules.Pricing.PublicApi;

namespace OrderPro.Modules.Engagement.Application.Promotions.Queries.GetMobilePromotionStatus;

internal sealed class PromotionStatusEvaluator(
    IDbConnectionFactory dbConnectionFactory,
    IDateTimeProvider dateTimeProvider,
    ICatalogClient catalogClient,
    ICustomerApi customerApi,
    IPricingApi pricingApi,
    ICatalogApi catalogApi,
    ILogger<PromotionStatusEvaluator>? logger = null)
    : IPromotionStatusEvaluator
{
    public async Task<IReadOnlyList<(Guid PromotionId, Result<MobilePromotionStatusResponse> Result)>> EvaluateManyAsync(
        Guid userId,
        Guid customerId,
        Guid storeId,
        IReadOnlyList<Guid> promotionIds,
        CustomerStorefrontAudience storefront,
        PromotionCartSnapshot? cart,
        CancellationToken cancellationToken)
    {
        var total = Stopwatch.StartNew();
        Guid[] ids = [.. promotionIds.Where(id => id != Guid.Empty).Distinct()];
        var results = new List<(Guid, Result<MobilePromotionStatusResponse>)>(ids.Length);
        if (ids.Length == 0)
        {
            return results;
        }

        DateTime now = dateTimeProvider.UtcNow;
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
        IReadOnlyList<DiscountCandidate> loaded = await DiscountSchemeLoader.LoadByIdsAsync(
            connection, ids, storefront.CustomerId, cancellationToken);
        var byId = loaded.ToDictionary(candidate => candidate.Scheme.Id);

        var audience = new DiscountAudience(
            storefront.CustomerId,
            storefront.CustomerCategoryIds.ToHashSet(),
            storefront.StoreCategoryIds.ToHashSet(),
            null,
            []);

        HashSet<Guid> assignedVendors = [];
        if (loaded.Any(candidate => candidate.ProductIds.Count == 0 && candidate.VendorIds.Count > 0))
        {
            Result<IReadOnlyList<Guid>> assigned = await customerApi.LookupAssignedVendorIdsForStoreAsync(
                storeId, cancellationToken);
            if (assigned.IsFailure)
            {
                return [.. ids.Select(id => (id, Result.Failure<MobilePromotionStatusResponse>(DiscountErrors.SupplyUnavailable)))];
            }

            assignedVendors = assigned.Value.Where(id => id != Guid.Empty).ToHashSet();
        }

        Result<SharedOfferScope> offerScope = await LoadSharedOfferScopeAsync(
            userId, customerId, storeId, loaded, cancellationToken);
        if (offerScope.IsFailure)
        {
            return [.. ids.Select(id => (id, Result.Failure<MobilePromotionStatusResponse>(offerScope.Error)))];
        }

        IReadOnlyList<PromotionCartLine> lines = cart?.Lines ?? [];
        Dictionary<Guid, CatalogProductDiscountFacts> productFacts = [];
        Guid[] factIds =
        [
            .. loaded
                .Where(candidate => candidate.Scheme.Category == DiscountCategory.Volume
                    && candidate.Tiers.Any(tier => tier.CalculationBasis == VolumeCalculationBasis.Carton)
                    && candidate.ProductIds.Count > 0)
                .SelectMany(candidate => offerScope.Value.OfferedByPromotion.GetValueOrDefault(candidate.Scheme.Id) ?? [])
                .Distinct()
        ];
        foreach (Guid[] batch in factIds.Chunk(100))
        {
            Result<IReadOnlyList<CatalogProductDiscountFacts>> factsResult =
                await catalogApi.GetProductDiscountFactsManyAsync(
                    batch, customerId, storeId, userId, cancellationToken);
            if (factsResult.IsFailure)
            {
                return [.. ids.Select(id => (id, Result.Failure<MobilePromotionStatusResponse>(factsResult.Error)))];
            }

            foreach (CatalogProductDiscountFacts fact in factsResult.Value)
            {
                productFacts[fact.ProductId] = fact;
            }
        }

        HashSet<Guid> nameIds = [.. lines.Select(line => line.ProductId)];
        foreach (DiscountCandidate candidate in loaded)
        {
            nameIds.UnionWith(offerScope.Value.OfferedByPromotion.GetValueOrDefault(candidate.Scheme.Id) ?? []);
        }

        IReadOnlyDictionary<Guid, string> productNames = nameIds.Count == 0
            ? new Dictionary<Guid, string>()
            : (await catalogClient.GetProductsAsync([.. nameIds], cancellationToken))
                .Where(product => product.Id != Guid.Empty)
                .GroupBy(product => product.Id)
                .ToDictionary(group => group.Key, group => group.First().Name ?? string.Empty);

        foreach (Guid promotionId in ids)
        {
            results.Add((promotionId, EvaluateOne(
                promotionId,
                byId,
                audience,
                offerScope.Value,
                assignedVendors,
                cart,
                lines,
                productFacts,
                productNames,
                now)));
        }

        total.Stop();
        if (logger is not null && logger.IsEnabled(LogLevel.Information))
        {
            logger.LogInformation(
                "promotion-batch-evaluation requested={Requested} distinct={Distinct} loaded={Loaded} cartLines={CartLines} elapsedMs={ElapsedMs}",
                promotionIds.Count,
                ids.Length,
                loaded.Count,
                lines.Count,
                total.ElapsedMilliseconds);
        }

        return results;
    }

    private static Result<MobilePromotionStatusResponse> EvaluateOne(
        Guid promotionId,
        Dictionary<Guid, DiscountCandidate> byId,
        DiscountAudience audience,
        SharedOfferScope offerScope,
        HashSet<Guid> assignedVendors,
        PromotionCartSnapshot? cart,
        IReadOnlyList<PromotionCartLine> lines,
        Dictionary<Guid, CatalogProductDiscountFacts> productFacts,
        IReadOnlyDictionary<Guid, string> productNames,
        DateTime now)
    {
        if (!byId.TryGetValue(promotionId, out DiscountCandidate? candidate)
            || !candidate.Scheme.IsRunning(now))
        {
            return Result.Failure<MobilePromotionStatusResponse>(DiscountErrors.NotFound(promotionId));
        }

        if (!DiscountAudiencePolicy.Matches(candidate, audience)
            || !candidate.Scheme.HasReservableCapacity(0))
        {
            return Result.Failure<MobilePromotionStatusResponse>(DiscountErrors.StoreNotAllowed);
        }

        HashSet<Guid> offeredProductIds = offerScope.OfferedByPromotion.GetValueOrDefault(promotionId) ?? [];
        ComboDiscountRules? comboRules = candidate.Scheme.ComboRules;
        if (!GetMobilePromotionsQueryHandler.IsOfferEligible(candidate, offeredProductIds, assignedVendors))
        {
            return Result.Failure<MobilePromotionStatusResponse>(DiscountErrors.StoreNotAllowed);
        }

        if (candidate.Scheme.Category == DiscountCategory.Combo
            && comboRules is null
            && candidate.ProductIds.Count > 0
            && candidate.ProductIds.Any(id => !offeredProductIds.Contains(id)))
        {
            return Result.Failure<MobilePromotionStatusResponse>(DiscountErrors.StoreNotAllowed);
        }

        PromotionCartLine[] vendorLines = PromotionStatusCartScope.VendorLines(candidate, lines);
        PromotionCartLine[] eligibleLines = PromotionStatusCartScope.EligibleLines(candidate, vendorLines);
        ComboQualification? comboQualification = comboRules?.Evaluate(
            eligibleLines.Select(line => (line.ProductId, line.Quantity)));
        long cartSubtotal = PromotionStatusCartScope.Subtotal(vendorLines);
        var cartProductIds = vendorLines.Select(line => line.ProductId).ToHashSet();

        List<(Guid? ProductId, string ProductName, LadderProgress? Progress, int PiecesPerCarton, int PackStep)> rawProgress =
            GetMobilePromotionStatusQueryHandler.BuildProgress(
                candidate, vendorLines, eligibleLines, productFacts, cartSubtotal, cartProductIds, comboQualification);
        rawProgress.RemoveAll(item => item.ProductId is Guid id && !offeredProductIds.Contains(id));

        List<MobilePromotionProgressItemResponse> progressItems =
        [
            .. rawProgress.Select(item =>
            {
                string name = item.ProductId is Guid productId
                    ? productNames.GetValueOrDefault(productId) ?? string.Empty
                    : string.Empty;
                LadderProgressResponse? progressResponse = ToProgressResponse(item.Progress);
                string? orderable = MobilePromotionStatusPolicy.OrderableRemainingNote(
                    candidate.Scheme,
                    candidate.Tiers,
                    item.Progress,
                    item.PiecesPerCarton,
                    item.PackStep);
                return new MobilePromotionProgressItemResponse(
                    item.ProductId,
                    name,
                    progressResponse,
                    orderable,
                    candidate.Scheme.Category == DiscountCategory.Combo && item.ProductId is Guid comboProductId
                        ? candidate.ProductQuantities?.GetValueOrDefault(comboProductId) ?? 0
                        : null);
            })
        ];

        PromotionCartAppliedDiscount? match = cart?.AppliedDiscounts
            .FirstOrDefault(entry => entry.DiscountId == candidate.Scheme.Id);
        bool applied = match is not null;
        long? appliedAmount = match?.AmountMinorUnits;
        bool? comboPurchaseMet = comboQualification is null
            ? null
            : comboQualification.IsEligible && candidate.Scheme.MinimumCartAmount <= cartSubtotal;

        string statusCode = MobilePromotionStatusPolicy.ResolveStatusCode(
            candidate,
            [.. rawProgress.Select(item => (item.ProductId, item.Progress))],
            applied,
            null,
            cart?.CouponCodes ?? [],
            comboPurchaseMet);
        bool amountDependsOnPricing = candidate.Scheme.MinimumCartAmount > 0
            || candidate.Tiers.Any(tier => tier.CalculationBasis == VolumeCalculationBasis.Amount);
        if (cart is { PricingComplete: false } && amountDependsOnPricing)
        {
            statusCode = MobilePromotionStatusCodes.Unavailable;
        }

        bool multiTier = candidate.Tiers.Count > 1;
        PromotionDiscoveryResponse discovery = PromotionDiscoveryMapper.ToResponse(candidate, now.AddDays(3));
        string? comboRewardKind = candidate.Scheme.Category == DiscountCategory.Combo
            ? comboRules?.RewardKind ?? candidate.Scheme.ValueKind.ToString()
            : null;

        return new MobilePromotionStatusResponse(
            candidate.Scheme.Id,
            cart?.CartId,
            cart?.CartRowVersion,
            cart?.PricingComplete ?? true,
            statusCode,
            comboQualification is not null || progressItems.Any(item =>
                item.Progress is { ShowProgress: true }
                || item.Progress is { ShowProgress: false, IsActive: true }),
            comboPurchaseMet ?? MobilePromotionStatusPolicy.IsPurchaseConditionMet(
                candidate.Scheme,
                [.. rawProgress.Select(item => (item.ProductId, item.Progress))]),
            applied,
            appliedAmount,
            discovery.Description,
            discovery.DiscountType,
            multiTier ? 0m : discovery.DiscountValue,
            candidate.Scheme.RequiresCode,
            candidate.Scheme.PaymentMethodId,
            candidate.Scheme.IsExclusive,
            candidate.Scheme.MinimumCartAmount,
            candidate.Scheme.MinimumQuantity,
            candidate.Scheme.StartsAtUtc,
            candidate.Scheme.EndsAtUtc,
            progressItems,
            [
                .. offeredProductIds
                    .Select(productId => new MobilePromotionProductResponse(
                        productId,
                        productNames.GetValueOrDefault(productId) ?? string.Empty))
            ],
            [.. candidate.CategoryIds],
            candidate.Scheme.Name,
            candidate.Scheme.Category.ToString(),
            comboQualification,
            comboRewardKind == "Fixed" ? "FixedAmount" : comboRewardKind,
            comboRules?.GiftOptions,
            candidate.Scheme.Category == DiscountCategory.Volume
                ? [
                    .. VolumeIndependentProgressPolicy.Evaluate(
                        candidate,
                        [
                            .. eligibleLines.Where(line => line.Quantity > 0).Select(line => new DiscountLine(
                                line.ItemId,
                                line.ProductId,
                                line.VendorId,
                                line.Quantity,
                                line.UnitPriceMinorUnits,
                                line.PiecesPerCarton,
                                line.CategoryIds.ToHashSet(),
                                line.VendorBranchId))
                        ])
                        .Select(tier => new VolumeTierProgressResponse(
                            tier.TierId,
                            tier.TierOrder,
                            tier.CalculationBasis,
                            tier.MinValue,
                            tier.MaxValue,
                            tier.CurrentValue,
                            tier.RemainingValue,
                            tier.ProgressPercent,
                            tier.IsEligible,
                            tier.IsSelected,
                            tier.ExceededMaximum,
                            tier.RewardText,
                            tier.Status,
                            tier.EligibleProductIds,
                            tier.DistinctProductCount,
                            tier.MinDistinctProducts,
                            tier.MaxDistinctProducts,
                            tier.MissingDistinctProducts,
                            tier.ExcessDistinctProducts,
                            tier.DistinctSatisfied,
                            tier.PurchaseSatisfied,
                            tier.DistinctProgressPercent,
                            tier.PurchaseProgressPercent))
                ]
                : null);
    }

    private async Task<Result<SharedOfferScope>> LoadSharedOfferScopeAsync(
        Guid userId,
        Guid customerId,
        Guid storeId,
        IReadOnlyList<DiscountCandidate> candidates,
        CancellationToken cancellationToken)
    {
        var offeredByPromotion = candidates.ToDictionary(candidate => candidate.Scheme.Id, _ => new HashSet<Guid>());
        if (candidates.Count == 0)
        {
            return new SharedOfferScope(offeredByPromotion);
        }

        Guid[] explicitProductIds =
        [
            .. candidates.SelectMany(candidate => candidate.ProductIds).Where(id => id != Guid.Empty).Distinct()
        ];
        HashSet<Guid> scopedExplicit = [];
        foreach (Guid[] batch in explicitProductIds.Chunk(500))
        {
            Result<IReadOnlyList<Guid>> scoped = await catalogApi.GetPromotionScopedProductIdsAsync(
                batch, customerId, storeId, userId, cancellationToken);
            if (scoped.IsFailure)
            {
                return Result.Failure<SharedOfferScope>(scoped.Error);
            }

            scopedExplicit.UnionWith(scoped.Value);
        }

        Dictionary<Guid, HashSet<Guid>> productsByCategory = [];
        Guid[] categoryIds =
        [
            .. candidates
                .Where(candidate => candidate.ProductIds.Count == 0)
                .SelectMany(candidate => candidate.CategoryIds)
                .Where(id => id != Guid.Empty)
                .Distinct()
        ];
        foreach (Guid categoryId in categoryIds)
        {
            Result<IReadOnlyList<Guid>> categoryProducts = await catalogApi.GetPromotionCategoryProductIdsAsync(
                [categoryId], customerId, storeId, userId, cancellationToken);
            if (categoryProducts.IsFailure)
            {
                return Result.Failure<SharedOfferScope>(categoryProducts.Error);
            }

            productsByCategory[categoryId] = [.. categoryProducts.Value];
        }

        HashSet<Guid> branchOfferedExplicit = [];
        Dictionary<Guid, HashSet<Guid>> vendorsByProduct = [];
        Dictionary<(Guid ProductId, Guid VendorId), bool> branchVendor = [];
        bool needsVendorCatalog = candidates.Any(candidate =>
            candidate.ProductIds.Count == 0 && candidate.VendorIds.Count > 0);
        Guid[] vendorSchemeIds =
        [
            .. candidates
                .Where(candidate => candidate.ProductIds.Count == 0)
                .SelectMany(candidate => candidate.VendorIds)
                .Where(id => id != Guid.Empty)
                .Distinct()
        ];
        Guid[] categoryProductIds = [.. productsByCategory.Values.SelectMany(set => set).Distinct()];
        HashSet<Guid> offerProductIds = [.. scopedExplicit, .. categoryProductIds];
        if (needsVendorCatalog && vendorSchemeIds.Length > 0)
        {
            Result<IReadOnlyList<CatalogProductLookupItem>> owned =
                await catalogApi.LookupActiveOwnedProductsAsync(vendorSchemeIds, cancellationToken);
            if (owned.IsFailure)
            {
                return Result.Failure<SharedOfferScope>(owned.Error);
            }

            offerProductIds.UnionWith(owned.Value.Select(item => item.Id));
        }

        if (offerProductIds.Count > 0)
        {
            Result<IReadOnlyList<PricingSupplyOffer>> offers = await StoreSupplyOfferScope.ResolveActiveAsync(
                customerApi,
                catalogApi,
                pricingApi,
                storeId,
                [.. offerProductIds],
                vendorIds: null,
                narrowedBranchId: null,
                cancellationToken);
            if (offers.IsFailure)
            {
                return Result.Failure<SharedOfferScope>(offers.Error);
            }

            foreach (PricingSupplyOffer offer in offers.Value)
            {
                branchVendor[(offer.ProductId, offer.VendorId)] = true;
                branchOfferedExplicit.Add(offer.ProductId);
                AddVendor(vendorsByProduct, offer.ProductId, offer.VendorId);
            }
        }

        foreach (DiscountCandidate candidate in candidates)
        {
            HashSet<Guid> offered = offeredByPromotion[candidate.Scheme.Id];
            if (candidate.ProductIds.Count > 0)
            {
                foreach (Guid productId in candidate.ProductIds)
                {
                    if (scopedExplicit.Contains(productId) && branchOfferedExplicit.Contains(productId))
                    {
                        offered.Add(productId);
                    }
                }

                if (candidate.VendorIds.Count > 0)
                {
                    offered.RemoveWhere(productId =>
                        !vendorsByProduct.TryGetValue(productId, out HashSet<Guid>? vendors)
                        || !vendors.Overlaps(candidate.VendorIds));
                }

                continue;
            }

            if (candidate.CategoryIds.Count > 0)
            {
                HashSet<Guid> categoryProducts = [];
                foreach (Guid categoryId in candidate.CategoryIds)
                {
                    if (productsByCategory.TryGetValue(categoryId, out HashSet<Guid>? set))
                    {
                        categoryProducts.UnionWith(set);
                    }
                }

                foreach (Guid productId in categoryProducts)
                {
                    if (candidate.VendorIds.Count == 0)
                    {
                        if (branchOfferedExplicit.Contains(productId))
                        {
                            offered.Add(productId);
                        }
                    }
                    else if (candidate.VendorIds.Any(vendorId => branchVendor.ContainsKey((productId, vendorId))))
                    {
                        offered.Add(productId);
                    }
                }

                continue;
            }

            if (candidate.VendorIds.Count == 0)
            {
                continue;
            }

            Guid[] vendorProductIds =
            [
                .. branchOfferedExplicit
                    .Where(productId =>
                        vendorsByProduct.TryGetValue(productId, out HashSet<Guid>? vendors)
                        && vendors.Overlaps(candidate.VendorIds))
                    .Distinct()
            ];
            foreach (Guid[] batch in vendorProductIds.Chunk(500))
            {
                Result<IReadOnlyList<Guid>> scoped = await catalogApi.GetPromotionScopedProductIdsAsync(
                    batch, customerId, storeId, userId, cancellationToken);
                if (scoped.IsFailure)
                {
                    return Result.Failure<SharedOfferScope>(scoped.Error);
                }

                offered.UnionWith(scoped.Value);
            }
        }

        return new SharedOfferScope(offeredByPromotion);
    }

    private static void AddVendor(
        Dictionary<Guid, HashSet<Guid>> vendorsByProduct,
        Guid productId,
        Guid vendorId)
    {
        if (!vendorsByProduct.TryGetValue(productId, out HashSet<Guid>? vendors))
        {
            vendors = [];
            vendorsByProduct[productId] = vendors;
        }

        vendors.Add(vendorId);
    }

    private static LadderProgressResponse? ToProgressResponse(LadderProgress? progress) =>
        progress is null
            ? null
            : new LadderProgressResponse(
                progress.ShowProgress,
                progress.IsActive,
                progress.Metric,
                progress.CountedQuantity,
                progress.UnitLabel,
                progress.TargetQuantity,
                progress.TargetLabel,
                progress.RemainingQuantity,
                progress.ProgressPercent,
                progress.ActiveLabel,
                progress.TargetReward);

    private sealed record SharedOfferScope(Dictionary<Guid, HashSet<Guid>> OfferedByPromotion);
}
