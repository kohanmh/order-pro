using System.Numerics;
using System.Data.Common;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Customers.PublicApi;
using OrderPro.Modules.Engagement.Application.Abstractions.Catalog;
using OrderPro.Modules.Engagement.Application.Abstractions.Discounts;
using OrderPro.Modules.Engagement.Application.Promotions.Queries.GetMobilePromotions;
using OrderPro.Modules.Engagement.Application.Promotions.Queries.GetPromotions;
using OrderPro.Modules.Engagement.Domain.Discounts;
using OrderPro.Modules.Engagement.Domain.Discounts.DiscountTiers;
using OrderPro.Modules.Pricing.PublicApi;
using OrderPro.Modules.Ordering.PublicApi;
using OrderPro.Modules.Catalog.PublicApi;

namespace OrderPro.Modules.Engagement.Application.Promotions.Queries.GetMobilePromotionStatus;

internal sealed class GetMobilePromotionStatusQueryHandler(
    IDbConnectionFactory dbConnectionFactory,
    IDateTimeProvider dateTimeProvider,
    ICatalogClient catalogClient,
    ICustomerStoreAccessApi customerApi,
    ICustomerDirectoryApi customerDirectory,
    IPricingApi pricingApi,
    IOrderingPromotionCartApi orderingCartApi,
    ICatalogApi catalogApi)
    : IQueryHandler<GetMobilePromotionStatusQuery, MobilePromotionStatusResponse>
{
    public async Task<Result<MobilePromotionStatusResponse>> Handle(
        GetMobilePromotionStatusQuery request,
        CancellationToken cancellationToken)
    {
        if (request.CustomerId == Guid.Empty
            || request.StoreId == Guid.Empty
            || request.PromotionId == Guid.Empty)
        {
            return Result.Failure<MobilePromotionStatusResponse>(DiscountErrors.StoreScopeRequired);
        }

        CustomerStorefrontAudience storefront;
        if (request.Storefront is not null)
        {
            storefront = request.Storefront;
        }
        else
        {
            CustomerStorefrontAudienceLookup audienceLookup = await customerApi.GetStorefrontAudienceAsync(
                request.UserId,
                request.CustomerId,
                request.StoreId,
                cancellationToken);
            Result<CustomerStorefrontAudience> audienceResult =
                GetMobilePromotionsQueryHandler.ResolveAudience(audienceLookup);
            if (audienceResult.IsFailure)
            {
                return Result.Failure<MobilePromotionStatusResponse>(audienceResult.Error);
            }

            storefront = audienceResult.Value;
        }
        DateTime now = dateTimeProvider.UtcNow;
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);

        DiscountCandidate? candidate = await DiscountSchemeLoader.LoadByIdAsync(
            connection,
            request.PromotionId,
            cancellationToken);
        if (candidate is null || !candidate.Scheme.IsRunning(now))
        {
            return Result.Failure<MobilePromotionStatusResponse>(DiscountErrors.NotFound(request.PromotionId));
        }

        var discountAudience = new DiscountAudience(
            storefront.CustomerId,
            storefront.CustomerCategoryIds.ToHashSet(),
            storefront.StoreCategoryIds.ToHashSet(),
            null,
            []);

        if (!DiscountAudiencePolicy.Matches(candidate, discountAudience)
            || !candidate.Scheme.HasReservableCapacity(0))
        {
            return Result.Failure<MobilePromotionStatusResponse>(DiscountErrors.StoreNotAllowed);
        }

        Result<HashSet<Guid>> offeredResult = await LoadOfferedProductIdsAsync(
            request, candidate, cancellationToken);
        if (offeredResult.IsFailure)
        {
            return Result.Failure<MobilePromotionStatusResponse>(offeredResult.Error);
        }
        HashSet<Guid> offeredProductIds = offeredResult.Value;
        ComboDiscountRules? comboRules = candidate.Scheme.ComboRules;
        HashSet<Guid> assignedVendors = await LoadAssignedVendorsAsync(
            request.StoreId,
            candidate,
            cancellationToken);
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

        PromotionCartSnapshot? cart = request.PreloadedCart;
        if (cart is null && request.CartId is Guid cartId)
        {
            if (string.IsNullOrWhiteSpace(request.CartRowVersion))
            {
                return Result.Failure<MobilePromotionStatusResponse>(DiscountErrors.InvalidRowVersion);
            }

            Result<PromotionCartSnapshot> cartResult = await orderingCartApi.GetLatestAsync(
                request.UserId,
                request.CustomerId,
                request.StoreId,
                cartId,
                request.BearerToken,
                request.PricingUserId,
                request.IsVisitorSession,
                cancellationToken);
            if (cartResult.IsFailure)
            {
                return Result.Failure<MobilePromotionStatusResponse>(cartResult.Error);
            }

            cart = cartResult.Value;
        }

        IReadOnlyList<PromotionCartLine> lines = cart?.Lines ?? [];
        PromotionCartLine[] vendorLines = PromotionStatusCartScope.VendorLines(candidate, lines);
        PromotionCartLine[] eligibleLines = PromotionStatusCartScope.EligibleLines(candidate, vendorLines);
        ComboQualification? comboQualification = comboRules?.Evaluate(
            eligibleLines.Select(line => (line.ProductId, line.Quantity)));
        Dictionary<Guid, CatalogProductDiscountFacts> productFacts = [];
        Guid[] offeredIds = candidate.Scheme.Category == DiscountCategory.Volume
            && VolumeQuantityPolicy.IsCarton(candidate.Scheme)
            && candidate.ProductIds.Count > 0
            ? [.. offeredProductIds]
            : [];
        foreach (Guid[] batch in offeredIds.Chunk(100))
        {
            Result<IReadOnlyList<CatalogProductDiscountFacts>> factsResult =
                await catalogApi.GetProductDiscountFactsManyAsync(
                    batch, request.CustomerId, request.StoreId, request.UserId, cancellationToken);
            if (factsResult.IsFailure)
            {
                return Result.Failure<MobilePromotionStatusResponse>(factsResult.Error);
            }
            foreach (CatalogProductDiscountFacts fact in factsResult.Value)
            {
                productFacts[fact.ProductId] = fact;
            }
        }
        long cartSubtotal = PromotionStatusCartScope.Subtotal(vendorLines);
        var cartProductIds = vendorLines.Select(line => line.ProductId).ToHashSet();

        List<(Guid? ProductId, string ProductName, LadderProgress? Progress, int PiecesPerCarton, int PackStep)> rawProgress =
            BuildProgress(candidate, vendorLines, eligibleLines, productFacts, cartSubtotal, cartProductIds, comboQualification);
        rawProgress.RemoveAll(item => item.ProductId is Guid id
            && !offeredProductIds.Contains(id));

        Guid[] nameIds =
        [
            .. rawProgress
                .Select(item => item.ProductId)
                .Where(id => id is Guid productId && productId != Guid.Empty)
                .Cast<Guid>()
                .Concat(offeredProductIds)
                .Distinct()
        ];
        IReadOnlyDictionary<Guid, string> productNames =
            (await catalogClient.GetProductsAsync(nameIds, cancellationToken))
            .Where(product => product.Id != Guid.Empty)
            .GroupBy(product => product.Id)
            .ToDictionary(group => group.Key, group => group.First().Name ?? string.Empty);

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
            .FirstOrDefault(entry => entry.DiscountId == candidate.Scheme.Id
                && entry.AmountMinorUnits > 0);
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
            || VolumeQuantityPolicy.IsRial(candidate.Scheme);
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
            candidate.Scheme.QuantityUnit.ToString(),
            comboQualification,
            comboRewardKind == "Fixed" ? "FixedAmount" : comboRewardKind,
            comboRules?.GiftOptions);
    }

    private sealed record ProgressCartLine(int Quantity, int PiecesPerCarton, int PackStep);

    private static ProgressCartLine AggregateLine(
        PromotionCartLine[] lines)
    {
        int quantity = lines.Sum(line => Math.Max(0, line.Quantity));
        int pieces = lines
            .Select(line => line.PiecesPerCarton)
            .Where(value => value > 0)
            .DefaultIfEmpty(0)
            .Min();
        int[] packaging = [.. lines.Select(line => line.PiecesPerCarton).Distinct()];
        return new ProgressCartLine(
            quantity,
            packaging.Length == 1 ? pieces : 0,
            lines.Select(line => line.PackStep).Where(value => value > 0).DefaultIfEmpty(0).Min());
    }

    internal static List<(Guid? ProductId, string ProductName, LadderProgress? Progress, int PiecesPerCarton, int PackStep)> BuildProgress(
        DiscountCandidate candidate,
        PromotionCartLine[] vendorLines,
        PromotionCartLine[] eligibleLines,
        Dictionary<Guid, CatalogProductDiscountFacts> productFacts,
        long cartSubtotal,
        IReadOnlySet<Guid> cartProductIds,
        ComboQualification? comboQualification = null)
    {
        var items = new List<(Guid? ProductId, string ProductName, LadderProgress? Progress, int PiecesPerCarton, int PackStep)>();
        if (candidate.Scheme.Category == DiscountCategory.Combo && comboQualification is not null)
        {
            int target = Math.Max(comboQualification.MinimumDistinctProducts,
                comboQualification.Products.Count(product => product.IsRequired));
            int qualified = comboQualification.QualifiedCount;
            bool amountMet = candidate.Scheme.MinimumCartAmount <= cartSubtotal;
            bool purchaseMet = comboQualification.IsEligible && amountMet;
            int distinctPercent = Math.Min(100, qualified * 100 / target);
            int amountPercent = candidate.Scheme.MinimumCartAmount > 0
                ? (int)Math.Min(100m, cartSubtotal * 100m / candidate.Scheme.MinimumCartAmount)
                : 100;
            int percent = purchaseMet ? 100 : Math.Min(99, Math.Min(distinctPercent, amountPercent));
            items.Add((null, string.Empty, new LadderProgress(
                true, purchaseMet, DiscountProgressMetrics.Items,
                qualified, "کالا", target, string.Empty,
                Math.Max(0, target - qualified), percent, string.Empty), 0, 0));
            return items;
        }
        Discount scheme = candidate.Scheme;

        IGrouping<(Guid ProductId, Guid? VendorBranchId), PromotionCartLine>[] groups =
        [
            .. eligibleLines
                .Where(line => line.ProductId != Guid.Empty && line.Quantity > 0)
                .GroupBy(line => (line.ProductId, line.VendorBranchId))
        ];

        void AddGroup(IGrouping<(Guid ProductId, Guid? VendorBranchId), PromotionCartLine> group)
        {
            ProgressCartLine line = AggregateLine(group.ToArray());
            PromotionCartLine[] productLines = [.. group];
            LadderProgress? progress = DiscountProgressPolicy.Calculate(
                candidate,
                line.Quantity,
                line.PiecesPerCarton,
                PromotionStatusCartScope.Subtotal(productLines),
                productLines.Select(other => other.ProductId).ToHashSet());
            items.Add((group.Key.ProductId, string.Empty, progress, line.PiecesPerCarton, line.PackStep));
        }

        void AddCartonAggregate(PromotionCartLine[] branchLines)
        {
            (BigInteger shareNumerator, BigInteger shareDenominator) =
                PositiveFractionMath.Sum(branchLines.Select(line => (line.Quantity, line.PiecesPerCarton)));
            long eligibleAmount = PromotionStatusCartScope.Subtotal(branchLines);

            LadderProgress? progress = LadderProgressPolicy.CalculateCartonAggregate(
                candidate.Scheme,
                candidate.Tiers,
                shareNumerator,
                shareDenominator,
                eligibleAmount);
            items.Add((null, string.Empty, progress, 0, 0));
        }

        if (scheme.Category == DiscountCategory.Volume && VolumeQuantityPolicy.IsRial(scheme))
        {
            long eligibleAmount = PromotionStatusCartScope.Subtotal(
                [.. eligibleLines.Where(line => line.Quantity > 0)]);
            DiscountTier? active = VolumeQuantityPolicy.SelectTierFor(
                scheme, candidate.Tiers, 0, 0, eligibleAmount);
            DiscountTier? next = candidate.Tiers
                .Where(tier => tier.ThresholdFrom > eligibleAmount)
                .OrderBy(tier => tier.ThresholdFrom)
                .ThenBy(tier => tier.Id)
                .FirstOrDefault();
            long? target = next is null ? null : decimal.ToInt64(decimal.Ceiling(next.ThresholdFrom));
            items.Add((null, string.Empty, new LadderProgress(
                true,
                active is not null,
                DiscountProgressMetrics.Amount,
                eligibleAmount,
                "ریال",
                target,
                next is null ? string.Empty : VolumeQuantityPolicy.RewardText(next),
                target is long goal ? Math.Max(0, goal - eligibleAmount) : 0,
                target is null || eligibleAmount >= target
                    ? 100
                    : (int)Math.Min(99, eligibleAmount * 100m / Math.Max(1, target.Value)),
                active is null ? string.Empty : VolumeQuantityPolicy.RewardText(active)), 0, 0));
            return items;
        }

        if (scheme.Category == DiscountCategory.Volume && !VolumeQuantityPolicy.IsCarton(scheme))
        {
            // A quantity ladder evaluates all eligible products together inside each
            // independent branch scope. Carton ladders remain per product below.
            foreach (IGrouping<Guid?, PromotionCartLine> branch in eligibleLines
                .Where(line => line.Quantity > 0)
                .GroupBy(line => line.VendorBranchId))
            {
                PromotionCartLine[] branchLines = [.. branch];
                int quantity = branchLines.Sum(line => line.Quantity);
                long eligibleAmount = PromotionStatusCartScope.Subtotal(branchLines);
                LadderProgress? progress = DiscountProgressPolicy.Calculate(
                    candidate, quantity, 0, eligibleAmount,
                    branchLines.Select(line => line.ProductId).ToHashSet());
                if (candidate.Tiers.Count > 0 && progress is { IsActive: true }
                    && VolumeQuantityPolicy.SelectTier(candidate.Tiers, quantity, eligibleAmount) is null)
                {
                    progress = progress with { IsActive = false, ActiveLabel = string.Empty };
                }
                items.Add((null, string.Empty, progress, 0, 0));
            }

            if (items.Count == 0)
            {
                LadderProgress? empty = DiscountProgressPolicy.Calculate(
                    candidate, 0, 0, 0, new HashSet<Guid>());
                items.Add((null, string.Empty, EmptyVolumeProgress(empty), 0, 0));
            }

            return items;
        }

        if (scheme.Category == DiscountCategory.Volume
            && VolumeQuantityPolicy.IsCarton(scheme))
        {
            // Carton volume (percent or fixed): one shared progress per vendor branch scope.
            IGrouping<(Guid? VendorId, Guid? VendorBranchId), PromotionCartLine>[] byBranch = eligibleLines
                .Where(line => line.Quantity > 0)
                .GroupBy(line => (line.VendorId, line.VendorBranchId))
                .OrderBy(group => group.Key.VendorBranchId)
                .ThenBy(group => group.Key.VendorId)
                .ToArray();
            if (byBranch.Length == 0)
            {
                LadderProgress? empty = LadderProgressPolicy.CalculateCartonAggregate(
                    scheme,
                    candidate.Tiers,
                    0,
                    1,
                    0);
                items.Add((null, string.Empty, EmptyVolumeProgress(empty), 0, 0));
                return items;
            }

            foreach (IGrouping<(Guid? VendorId, Guid? VendorBranchId), PromotionCartLine> branchGroup in byBranch)
            {
                AddCartonAggregate([.. branchGroup]);
            }

            return items;
        }

        if (scheme.Category == DiscountCategory.Volume && candidate.ProductIds.Count > 0)
        {
            foreach (Guid productId in candidate.ProductIds.OrderBy(id => id))
            {
                IGrouping<(Guid ProductId, Guid? VendorBranchId), PromotionCartLine>[] matching =
                [.. groups.Where(group => group.Key.ProductId == productId)];
                if (matching.Length > 0)
                {
                    foreach (IGrouping<(Guid ProductId, Guid? VendorBranchId), PromotionCartLine> group in matching)
                    {
                        AddGroup(group);
                    }
                    continue;
                }

                productFacts.TryGetValue(productId, out CatalogProductDiscountFacts? fact);
                int pieces = Math.Max(0, fact?.PiecesPerCarton ?? 0);
                LadderProgress? empty = DiscountProgressPolicy.Calculate(
                    candidate, 0, pieces, 0, new HashSet<Guid>());
                items.Add((productId, string.Empty, EmptyVolumeProgress(empty), pieces, Math.Max(0, fact?.PackSize ?? 0)));
            }

            return items;
        }

        if (scheme.Category == DiscountCategory.Volume)
        {
            // Open/category volume (non-carton): progress per cart line that participates.
            if (groups.Length == 0)
            {
                LadderProgress? empty = DiscountProgressPolicy.Calculate(
                    candidate,
                    0,
                    0,
                    cartSubtotal,
                    cartProductIds);
                items.Add((null, string.Empty, EmptyVolumeProgress(empty), 0, 0));
                return items;
            }

            foreach (IGrouping<(Guid ProductId, Guid? VendorBranchId), PromotionCartLine> group in
                groups.OrderBy(group => group.Key.ProductId))
            {
                AddGroup(group);
            }

            return items;
        }

        if (scheme.Category == DiscountCategory.Product)
        {
            bool met = eligibleLines.Length > 0;
            items.Add((null, string.Empty, new LadderProgress(
                true, met, DiscountProgressMetrics.Items,
                met ? 1 : 0, "کالا", 1, string.Empty,
                met ? 0 : 1, met ? 100 : 0, string.Empty), 0, 0));
        }

        if (scheme.Category == DiscountCategory.Combo && comboQualification is null && candidate.ProductIds.Count > 0)
        {
            foreach (Guid productId in candidate.ProductIds.OrderBy(id => id))
            {
                int actual = vendorLines.Where(line => line.ProductId == productId)
                    .Sum(line => Math.Max(0, line.Quantity));
                int required = candidate.ProductQuantities?.GetValueOrDefault(productId) ?? 0;
                int target = Math.Max(1, required);
                bool met = eligibleLines.Length > 0
                    && actual > 0 && (required == 0 || actual == required);
                int percent = actual > target ? 0 : Math.Min(99, actual * 100 / target);
                if (met)
                {
                    percent = 100;
                }
                LadderProgress progress = new(
                    true, met, DiscountProgressMetrics.Quantity,
                    actual, "عدد", target, string.Empty,
                    Math.Max(0, target - actual), percent, string.Empty);
                items.Add((productId, string.Empty, progress, 0, 0));
            }
        }

        if (scheme.Category is DiscountCategory.Cart or DiscountCategory.Combo or DiscountCategory.Product
            && scheme.MinimumCartAmount > 0)
        {
            long target = decimal.ToInt64(decimal.Ceiling(scheme.MinimumCartAmount));
            bool met = cartSubtotal >= target;
            int percent = met ? 100 : (int)Math.Min(99, cartSubtotal * 100m / target);
            items.Add((null, string.Empty, new LadderProgress(
                true, met, DiscountProgressMetrics.Amount,
                cartSubtotal, "ریال", target, string.Empty,
                Math.Max(0, target - cartSubtotal), percent, string.Empty), 0, 0));
        }

        if (items.Count > 0 || comboQualification is not null)
        {
            return items;
        }

        if (vendorLines.Length == 0)
        {
            items.Add((null, string.Empty, new LadderProgress(
                true, false, DiscountProgressMetrics.Items,
                0, "کالا", 1, string.Empty, 1, 0, string.Empty), 0, 0));
            return items;
        }

        LadderProgress? cartOrCombo = DiscountProgressPolicy.Calculate(
            candidate,
            0,
            0,
            cartSubtotal,
            cartProductIds);
        items.Add((null, string.Empty, cartOrCombo, 0, 0));
        return items;
    }

    private static LadderProgress? EmptyVolumeProgress(LadderProgress? progress)
    {
        if (progress is not { IsActive: true })
        {
            return progress;
        }

        bool cartonShare = progress.Metric == DiscountProgressMetrics.CartonShare;
        return progress with
        {
            ShowProgress = true,
            IsActive = false,
            Metric = cartonShare
                ? DiscountProgressMetrics.CartonShare
                : DiscountProgressMetrics.Quantity,
            CountedQuantity = 0,
            TargetQuantity = cartonShare ? 1000 : 1,
            RemainingQuantity = cartonShare ? 1000 : 1,
            ProgressPercent = 0
        };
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

    private async Task<Result<HashSet<Guid>>> LoadOfferedProductIdsAsync(
        GetMobilePromotionStatusQuery request,
        DiscountCandidate candidate,
        CancellationToken cancellationToken)
    {
        Guid[] productIds = [.. candidate.ProductIds.Where(id => id != Guid.Empty)];
        if (productIds.Length > 0)
        {
            Result<IReadOnlyList<Guid>> scoped = await catalogApi.GetPromotionScopedProductIdsAsync(
                productIds, request.CustomerId, request.StoreId, request.UserId, cancellationToken);
            if (scoped.IsFailure)
            {
                return Result.Failure<HashSet<Guid>>(scoped.Error);
            }
            productIds = [.. scoped.Value];
        }
        if (candidate.ProductIds.Count == 0 && candidate.CategoryIds.Count > 0)
        {
            Result<IReadOnlyList<Guid>> categoryProducts =
                await catalogApi.GetPromotionCategoryProductIdsAsync(
                    [.. candidate.CategoryIds], request.CustomerId, request.StoreId,
                    request.UserId, cancellationToken);
            if (categoryProducts.IsFailure)
            {
                return Result.Failure<HashSet<Guid>>(categoryProducts.Error);
            }
            productIds = [.. categoryProducts.Value];
        }
        if (productIds.Length == 0 && candidate.VendorIds.Count == 0)
        {
            return Result.Success(new HashSet<Guid>());
        }

        IReadOnlyList<Guid> branchIds = await customerDirectory.GetStoreVendorBranchIdsAsync(
            request.StoreId,
            cancellationToken);
        if (branchIds.Count == 0)
        {
            return Result.Success(new HashSet<Guid>());
        }

        if (productIds.Length == 0)
        {
            IReadOnlyList<PricingActiveBranchProduct> vendorProducts =
                await pricingApi.GetActiveBranchProductsAsync(branchIds, cancellationToken);
            Guid[] vendorProductIds =
            [
                .. vendorProducts.Where(product => candidate.VendorIds.Contains(product.VendorId))
                    .Select(product => product.ProductId).Distinct()
            ];
            HashSet<Guid> scopedIds = [];
            foreach (Guid[] batch in vendorProductIds.Chunk(500))
            {
                Result<IReadOnlyList<Guid>> scoped = await catalogApi.GetPromotionScopedProductIdsAsync(
                    batch, request.CustomerId, request.StoreId, request.UserId, cancellationToken);
                if (scoped.IsFailure)
                {
                    return Result.Failure<HashSet<Guid>>(scoped.Error);
                }
                scopedIds.UnionWith(scoped.Value);
            }
            return scopedIds;
        }

        HashSet<Guid> offered = [];
        foreach (Guid[] batch in productIds.Chunk(500))
        {
            IReadOnlyList<PricingActiveBranchProduct> products =
                await pricingApi.GetActiveBranchProductsAsync(branchIds, batch, cancellationToken);
            offered.UnionWith(products
                .Where(product => candidate.VendorIds.Count == 0
                    || candidate.VendorIds.Contains(product.VendorId))
                .Select(product => product.ProductId));
        }
        return offered;
    }

    private async Task<HashSet<Guid>> LoadAssignedVendorsAsync(
        Guid storeId,
        DiscountCandidate candidate,
        CancellationToken cancellationToken)
    {
        if (candidate.ProductIds.Count > 0 || candidate.VendorIds.Count == 0)
        {
            return [];
        }

        IReadOnlyList<Guid> assigned = await customerDirectory.GetAssignedVendorIdsForStoreAsync(
            storeId,
            cancellationToken);
        return assigned.Where(id => id != Guid.Empty).ToHashSet();
    }
}
