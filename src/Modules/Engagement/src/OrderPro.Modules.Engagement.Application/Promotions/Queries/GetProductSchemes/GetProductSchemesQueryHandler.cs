using System.Data.Common;
using System.Diagnostics;
using Microsoft.Extensions.Logging;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Catalog.PublicApi;
using OrderPro.Modules.Engagement.Application.Abstractions.Discounts;
using OrderPro.Modules.Engagement.Application.Promotions.Queries.GetMobilePromotions;
using OrderPro.Modules.Engagement.Application.Promotions.Queries.GetPromotions;
using OrderPro.Modules.Engagement.Domain.Discounts;
using OrderPro.Modules.Ordering.PublicApi;

namespace OrderPro.Modules.Engagement.Application.Promotions.Queries.GetProductSchemes;

internal sealed class GetProductSchemesQueryHandler(
    IDbConnectionFactory dbConnectionFactory,
    IDateTimeProvider dateTimeProvider,
    ICatalogApi catalogApi,
    IOrderingPromotionCartApi orderingCartApi,
    IDiscountEvaluationContextResolver scopeResolver,
    ILogger<GetProductSchemesQueryHandler> logger)
    : IQueryHandler<GetProductSchemesQuery, IReadOnlyList<PromotionDiscoveryResponse>>
{
    public async Task<Result<IReadOnlyList<PromotionDiscoveryResponse>>> Handle(
        GetProductSchemesQuery request,
        CancellationToken cancellationToken)
    {
        if (request.ProductId == Guid.Empty)
        {
            return Result.Failure<IReadOnlyList<PromotionDiscoveryResponse>>(DiscountErrors.InvalidPreview);
        }

        Guid? customerId = request.CustomerId;
        IReadOnlyList<Guid> customerCategoryIds = request.CustomerCategoryIds ?? [];
        IReadOnlyList<Guid> storeCategoryIds = request.StoreCategoryIds ?? [];
        IReadOnlyList<Guid> categoryIds = request.CategoryIds ?? [];
        int piecesPerCarton = Math.Max(0, request.PiecesPerCarton);
        Guid[] vendorIds = [];
        Guid productVendorId = Guid.Empty;

        DiscountSchemeScope? resolvedScope = null;
        if (request.StoreId is Guid storeId && storeId != Guid.Empty && customerId is Guid scopedCustomer)
        {
            if (request.UserId == Guid.Empty)
            {
                return Result.Failure<IReadOnlyList<PromotionDiscoveryResponse>>(DiscountErrors.StoreScopeRequired);
            }

            Result<DiscountEvaluationContext> scopeResult = await scopeResolver.ResolveStorefrontAsync(
                request.UserId,
                scopedCustomer,
                storeId,
                DiscountEvaluationPurpose.ProductDetails,
                dateTimeProvider.UtcNow,
                productIds: [request.ProductId],
                cancellationToken: cancellationToken);
            if (scopeResult.IsFailure)
            {
                return Result.Failure<IReadOnlyList<PromotionDiscoveryResponse>>(scopeResult.Error);
            }

            DiscountEvaluationContext scope = scopeResult.Value;
            if (scope.State == DiscountScopeState.Empty)
            {
                return Result.Failure<IReadOnlyList<PromotionDiscoveryResponse>>(DiscountErrors.StoreNotAllowed);
            }

            customerId = scope.CustomerId;
            customerCategoryIds = [.. scope.CustomerCategoryIds];
            storeCategoryIds = [.. scope.StoreCategoryIds];
            DiscountProductContext? product = scope.Products.FirstOrDefault(item => item.ProductId == request.ProductId);
            if (product is null)
            {
                Result<CatalogProductDiscountFacts> factsResult = await catalogApi.GetProductDiscountFactsAsync(
                    request.ProductId,
                    scopedCustomer,
                    storeId,
                    request.UserId,
                    cancellationToken);
                if (factsResult.IsFailure)
                {
                    return Result.Failure<IReadOnlyList<PromotionDiscoveryResponse>>(factsResult.Error);
                }

                return Result.Failure<IReadOnlyList<PromotionDiscoveryResponse>>(
                    factsResult.Value.VendorId == Guid.Empty
                        ? DiscountErrors.ProductVendorUnknown(request.ProductId, factsResult.Value.ProductName)
                        : DiscountErrors.StoreNotAllowed);
            }

            if (product.CategoryIds.Count > 0)
            {
                categoryIds = [.. product.CategoryIds];
            }

            if (product.PiecesPerCarton > 0)
            {
                piecesPerCarton = product.PiecesPerCarton;
            }

            productVendorId = product.VendorId;
            vendorIds = [productVendorId];
            resolvedScope = scope.ToSchemeScope([request.ProductId], categoryIds, customerId.HasValue) with
            {
                VendorIds = vendorIds
            };
        }

        CartProgressContext cart = await LoadCartProgressAsync(
            request,
            customerId,
            piecesPerCarton,
            cancellationToken);
        bool cartProgressAvailable = !cart.Unavailable;

        DateTime now = dateTimeProvider.UtcNow;
        var load = Stopwatch.StartNew();
        DiscountSchemeLoadTelemetry.Begin();
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
        IReadOnlyList<DiscountCandidate> candidates;
        try
        {
            candidates = await DiscountSchemeLoader.LoadRunningAsync(
                connection,
                now,
                excludeRequiresCode: true,
                scope: resolvedScope ?? new DiscountSchemeScope(
                    [request.ProductId],
                    categoryIds,
                    customerId,
                    customerCategoryIds,
                    storeCategoryIds,
                    vendorIds,
                    FilterAudienceCategories: customerId.HasValue),
                cancellationToken: cancellationToken);
        }
        finally
        {
            load.Stop();
        }

        var telemetrySnapshot = DiscountSchemeLoadTelemetry.Snapshot();
        DiscountSchemeLoadTelemetry.End();

        var audience = new DiscountAudience(
            customerId,
            customerCategoryIds.ToHashSet(),
            storeCategoryIds.ToHashSet(),
            null,
            []);
        HashSet<Guid> focusCategories = [.. categoryIds];
        PromotionDiscoveryResponse[] items = DiscountDiscoveryPolicy
            .ProductSchemes(candidates, request.ProductId, focusCategories, now)
            .Where(x => x.AudienceEvaluated && DiscountAudiencePolicy.Matches(x, audience))
            .Where(x => productVendorId == Guid.Empty
                || x.VendorIds.Count == 0
                || x.VendorIds.Contains(productVendorId))
            .Select(x =>
            {
                LadderProgress? progress = ResolveSchemeProgress(
                    cartProgressAvailable,
                    x,
                    request,
                    piecesPerCarton,
                    cart);
                LadderProgressResponse? progressResponse = progress is null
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
                PromotionDiscoveryResponse response = PromotionDiscoveryMapper.ToResponse(
                    x,
                    now.AddDays(3),
                    progressResponse,
                    endingSoonOverride: false);
                if (x.Scheme.Category != DiscountCategory.Volume || !cartProgressAvailable)
                {
                    return response;
                }

                return response with
                {
                    Tiers =
                    [
                        .. VolumeIndependentProgressPolicy.Evaluate(
                            x,
                            BuildSchemeLines(x, request.ProductId, Math.Max(0, request.Quantity), piecesPerCarton, cart))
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
                };
            })
            .ToArray();

        if (logger.IsEnabled(LogLevel.Information))
        {
            if (telemetrySnapshot.Available)
            {
                logger.LogInformation(
                    "product-schemes schemes={Schemes} cartLines={CartLines} loadMs={LoadMs} candidateMs={CandidateMs} audienceMs={AudienceMs} cacheWaitMs={CacheWaitMs} cacheHit={CacheHit} cacheMiss={CacheMiss} cacheHits={CacheHits} cacheMisses={CacheMisses} sqlCommands={SqlCommands} candidates={Candidates} audienceRejected={AudienceRejected} loadedDiscounts={LoadedDiscounts} status=success telemetry=available",
                    items.Length,
                    cart.ProductIds.Count,
                    load.ElapsedMilliseconds,
                    telemetrySnapshot.CandidateQueryMs,
                    telemetrySnapshot.AudienceQueryMs,
                    telemetrySnapshot.AudienceCacheWaitMs,
                    telemetrySnapshot.AudienceCacheHit,
                    telemetrySnapshot.AudienceCacheMiss,
                    telemetrySnapshot.CacheHitCount,
                    telemetrySnapshot.CacheMissCount,
                    telemetrySnapshot.SqlCommandCount,
                    telemetrySnapshot.CandidateDiscountCount,
                    telemetrySnapshot.AudienceRejectedCount,
                    telemetrySnapshot.LoadedDiscountCount);
            }
            else
            {
                logger.LogInformation(
                    "product-schemes schemes={Schemes} cartLines={CartLines} loadMs={LoadMs} status=success telemetry=unavailable",
                    items.Length,
                    cart.ProductIds.Count,
                    load.ElapsedMilliseconds);
            }
        }

        return items;
    }

    private static LadderProgress? ResolveSchemeProgress(
        bool cartProgressAvailable,
        DiscountCandidate candidate,
        GetProductSchemesQuery request,
        int piecesPerCarton,
        CartProgressContext cart)
    {
        if (!cartProgressAvailable)
        {
            return null;
        }

        if (candidate.Scheme.Category == DiscountCategory.Volume)
        {
            return VolumeIndependentProgressPolicy.Summarize(
                candidate,
                BuildSchemeLines(candidate, request.ProductId, Math.Max(0, request.Quantity), piecesPerCarton, cart));
        }

        return DiscountProgressPolicy.Calculate(
            candidate,
            Math.Max(0, request.Quantity),
            piecesPerCarton,
            cart.SubtotalMinorUnits,
            cart.ProductIds.ToHashSet());
    }

    private async Task<CartProgressContext> LoadCartProgressAsync(
        GetProductSchemesQuery request,
        Guid? customerId,
        int focusPiecesPerCarton,
        CancellationToken cancellationToken)
    {
        if (request.StoreId is not Guid storeId
            || storeId == Guid.Empty
            || customerId is not Guid scopedCustomer
            || request.UserId == Guid.Empty)
        {
            return CartProgressContext.FromRequest(request, focusPiecesPerCarton);
        }

        Result<PromotionCartQuantitySnapshot> snapshot = await orderingCartApi.GetQuantitySnapshotAsync(
            request.UserId,
            scopedCustomer,
            storeId,
            request.CartId,
            cancellationToken);
        if (snapshot.IsFailure)
        {
            return CartProgressContext.UnavailableProgress();
        }

        Dictionary<Guid, int> quantities = [];
        Dictionary<Guid, long> prices = [];
        long subtotal = 0;
        foreach (PromotionCartQuantityLine line in snapshot.Value.Lines)
        {
            if (line.ProductId == Guid.Empty || line.Quantity <= 0)
            {
                continue;
            }

            quantities[line.ProductId] = quantities.GetValueOrDefault(line.ProductId) + line.Quantity;
            prices[line.ProductId] = Math.Max(prices.GetValueOrDefault(line.ProductId), Math.Max(0, line.UnitPriceMinorUnits));
            subtotal += Math.Max(0, line.UnitPriceMinorUnits) * line.Quantity;
        }

        Guid focusId = request.ProductId;
        if (request.Quantity > 0)
        {
            quantities[focusId] = Math.Max(quantities.GetValueOrDefault(focusId), request.Quantity);
        }

        Guid[] productIds = [.. quantities.Keys];
        Dictionary<Guid, int> pieces = productIds.ToDictionary(id => id, _ => 0);
        pieces[focusId] = focusPiecesPerCarton;
        if (productIds.Length > 0)
        {
            foreach (Guid[] batch in productIds.Chunk(CatalogProductDiscountFactsLimits.MaxProductIds))
            {
                cancellationToken.ThrowIfCancellationRequested();
                Result<IReadOnlyList<CatalogProductDiscountFacts>> facts =
                    await catalogApi.GetProductDiscountFactsManyAsync(
                        batch,
                        scopedCustomer,
                        storeId,
                        request.UserId,
                        cancellationToken);
                if (facts.IsFailure)
                {
                    return CartProgressContext.UnavailableProgress();
                }

                foreach (CatalogProductDiscountFacts fact in facts.Value)
                {
                    pieces[fact.ProductId] = Math.Max(0, fact.PiecesPerCarton);
                }
            }

            pieces[focusId] = focusPiecesPerCarton > 0 ? focusPiecesPerCarton : pieces.GetValueOrDefault(focusId);
        }

        return new CartProgressContext(
            productIds,
            [.. productIds.Select(id => quantities[id])],
            [.. productIds.Select(id => pieces.GetValueOrDefault(id))],
            subtotal,
            null,
            [.. productIds.Select(id => prices.GetValueOrDefault(id))]);
    }

    private static DiscountLine[] BuildSchemeLines(
        DiscountCandidate candidate,
        Guid focusProductId,
        int focusQuantity,
        int focusPiecesPerCarton,
        CartProgressContext cart)
    {
        var lines = new List<DiscountLine>();
        bool includedFocus = false;
        for (int index = 0; index < cart.ProductIds.Count; index++)
        {
            Guid productId = cart.ProductIds[index];
            if (!candidate.ProductIds.Contains(productId) && productId != focusProductId)
            {
                continue;
            }

            int quantity = index < cart.Quantities.Count ? Math.Max(0, cart.Quantities[index]) : 0;
            int pieces = index < cart.PiecesPerCarton.Count ? Math.Max(0, cart.PiecesPerCarton[index]) : 0;
            long price = index < cart.UnitPrices.Count ? Math.Max(0, cart.UnitPrices[index]) : 0;
            if (productId == focusProductId)
            {
                quantity = Math.Max(quantity, focusQuantity);
                pieces = focusPiecesPerCarton > 0 ? focusPiecesPerCarton : pieces;
                includedFocus = true;
            }

            if (quantity <= 0 || !candidate.ProductIds.Contains(productId))
            {
                continue;
            }

            lines.Add(new DiscountLine(Guid.NewGuid(), productId, null, quantity, price, pieces, new HashSet<Guid>()));
        }

        if (!includedFocus && focusQuantity > 0 && candidate.ProductIds.Contains(focusProductId))
        {
            lines.Add(new DiscountLine(
                Guid.NewGuid(),
                focusProductId,
                null,
                focusQuantity,
                0,
                focusPiecesPerCarton,
                new HashSet<Guid>()));
        }

        return [.. lines];
    }

    private sealed record CartProgressContext(
        IReadOnlyList<Guid> ProductIds,
        IReadOnlyList<int> Quantities,
        IReadOnlyList<int> PiecesPerCarton,
        long SubtotalMinorUnits,
        Error? Error,
        IReadOnlyList<long> UnitPrices,
        bool Unavailable = false)
    {
        public static CartProgressContext FromRequest(GetProductSchemesQuery request, int focusPiecesPerCarton)
        {
            IReadOnlyList<Guid> ids = request.CartProductIds ?? [];
            IReadOnlyList<int> quantities = request.CartProductQuantities ?? [];
            IReadOnlyList<int> pieces = request.CartProductPiecesPerCarton ?? [];
            if (pieces.Count == 0 && ids.Count > 0)
            {
                pieces = [.. ids.Select(id => id == request.ProductId ? focusPiecesPerCarton : 0)];
            }

            return new CartProgressContext(
                ids,
                quantities,
                pieces,
                Math.Max(0, request.CartSubtotalMinorUnits),
                null,
                [.. ids.Select(_ => 0L)]);
        }

        public static CartProgressContext UnavailableProgress() =>
            new([], [], [], 0, null, [], Unavailable: true);
    }
}
