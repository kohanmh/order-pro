using System.Data.Common;
using System.Diagnostics;
using Dapper;
using Microsoft.Extensions.Logging;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Ordering.Application.Abstractions.Catalog;
using OrderPro.Modules.Ordering.Application.Abstractions.Customers;
using OrderPro.Modules.Ordering.Application.Abstractions.Engagement;
using OrderPro.Modules.Ordering.Application.Abstractions.Inventory;
using OrderPro.Modules.Ordering.Application.Abstractions.Pricing;
using OrderPro.Modules.Ordering.Domain;
using OrderPro.Modules.Ordering.Domain.Carts;

namespace OrderPro.Modules.Ordering.Application.Carts.Queries.GetCartDiscountSuggestions;

internal sealed class GetCartDiscountSuggestionsQueryHandler(
    IDbConnectionFactory dbConnectionFactory,
    ICustomerRuleClient customerRules,
    ICatalogRuleClient catalogRules,
    ICatalogProductLookupClient catalogProducts,
    IPricingQuoteClient pricing,
    IEngagementDiscountClient discounts,
    IInventoryAvailabilityClient inventory,
    ILogger<GetCartDiscountSuggestionsQueryHandler> logger)
    : IQueryHandler<GetCartDiscountSuggestionsQuery, IReadOnlyList<CartDiscountSuggestionResponse>>
{
    private const int SuggestionCount = 5;
    private const int MaximumNewCandidates = 80;

    public async Task<Result<IReadOnlyList<CartDiscountSuggestionResponse>>> Handle(
        GetCartDiscountSuggestionsQuery request,
        CancellationToken cancellationToken)
    {
        var stopwatch = Stopwatch.StartNew();
        if (request.ActorUserId == Guid.Empty || request.CartId == Guid.Empty)
        {
            return Result.Failure<IReadOnlyList<CartDiscountSuggestionResponse>>(
                CartErrors.NotFound(request.CartId));
        }

        (CartScope? scope, CurrentCartItem[] currentItems) = await LoadCartAsync(request, cancellationToken);
        if (scope is null)
        {
            return Result.Failure<IReadOnlyList<CartDiscountSuggestionResponse>>(
                CartErrors.NotFound(request.CartId));
        }

        Result<CustomerDiscountFacts> audience = await customerRules.GetAsync(
            scope.CustomerId,
            scope.StoreId,
            request.BearerToken,
            cancellationToken);
        if (audience.IsFailure)
        {
            return Result.Failure<IReadOnlyList<CartDiscountSuggestionResponse>>(audience.Error);
        }

        Result<IReadOnlyList<Guid>> candidateResult = await discounts.GetProductCandidatesAsync(
            scope.CustomerId,
            audience.Value.CustomerCategoryIds,
            audience.Value.StoreCategoryIds,
            request.BearerToken,
            cancellationToken);
        if (candidateResult.IsFailure)
        {
            return Result.Failure<IReadOnlyList<CartDiscountSuggestionResponse>>(candidateResult.Error);
        }

        using var remoteGate = new SemaphoreSlim(8);
        var existingProductIds = currentItems.Select(item => item.ProductId).ToHashSet();
        int newCandidateLimit = Math.Max(0, Math.Min(
            MaximumNewCandidates,
            99 - currentItems.Length));
        Guid[] newProductIds = candidateResult.Value
            .Where(id => id != Guid.Empty && !existingProductIds.Contains(id))
            .Distinct()
            .Take(newCandidateLimit)
            .ToArray();
        Guid[] factProductIds = existingProductIds.Concat(newProductIds).Distinct().ToArray();
        if (factProductIds.Length == 0)
        {
            return Array.Empty<CartDiscountSuggestionResponse>();
        }

        Result<IReadOnlyDictionary<Guid, CatalogDiscountFacts>> factResult =
            await catalogRules.GetManyAsync(
                factProductIds,
                scope.CustomerId,
                scope.StoreId,
                request.BearerToken,
                cancellationToken);
        if (factResult.IsFailure)
        {
            return Result.Failure<IReadOnlyList<CartDiscountSuggestionResponse>>(factResult.Error);
        }

        Candidate?[] existingLoaded = await Task.WhenAll(currentItems.Select(item =>
            LoadExistingCandidateAsync(
                item,
                scope,
                request.BearerToken,
                factResult.Value,
                cancellationToken)));
        if (existingLoaded.Any(candidate => candidate is null))
        {
            logger.LogWarning(
                "Discount suggestions failed to load one or more existing cart lines for cart {CartId}",
                request.CartId);
            return Result.Failure<IReadOnlyList<CartDiscountSuggestionResponse>>(
                OrderingErrors.ExternalCallFailed);
        }

        Candidate?[] newLoaded = await LoadNewCandidatesAsync(
            newProductIds,
            scope,
            request.BearerToken,
            factResult.Value,
            cancellationToken);

        Candidate[] candidates = existingLoaded.Concat(newLoaded).OfType<Candidate>().ToArray();
        if (candidates.Length == 0)
        {
            return Array.Empty<CartDiscountSuggestionResponse>();
        }

        Result<IReadOnlyList<CartPricePreviewResult>> currentPreviewResult =
            await PreviewAsync(candidates, audience.Value, scope, request.BearerToken, cancellationToken);
        if (currentPreviewResult.IsFailure)
        {
            return Result.Failure<IReadOnlyList<CartDiscountSuggestionResponse>>(currentPreviewResult.Error);
        }

        IReadOnlyDictionary<Guid, CartPricePreviewResult> currentPreviews = IndexPreviews(currentPreviewResult.Value);
        CandidateTargetPlan[] targetPlans = candidates
            .Select(candidate => CandidateTarget.Create(
                candidate,
                currentPreviews.GetValueOrDefault(candidate.ItemId)))
            .Where(target => target.TargetQuantity > target.Candidate.CurrentQuantity)
            .ToArray();
        if (targetPlans.Length == 0)
        {
            return Array.Empty<CartDiscountSuggestionResponse>();
        }

        CandidateTarget?[] repricedTargets = await Task.WhenAll(targetPlans.Select(target =>
            RepriceTargetAsync(target, scope, request.BearerToken, remoteGate, cancellationToken)));
        if (repricedTargets.Any(target => target is null))
        {
            logger.LogWarning(
                "Discount suggestions failed to reprice one or more target quantities for cart {CartId}",
                request.CartId);
        }

        CandidateTarget[] targets = repricedTargets.OfType<CandidateTarget>().ToArray();
        if (targets.Length == 0)
        {
            return Result.Failure<IReadOnlyList<CartDiscountSuggestionResponse>>(
                OrderingErrors.PricingQuoteFailed);
        }

        Result<IReadOnlyList<CartPricePreviewResult>> targetPreviewResult = await PreviewTargetsAsync(
            targets,
            audience.Value,
            scope,
            request.BearerToken,
            cancellationToken);
        if (targetPreviewResult.IsFailure)
        {
            return Result.Failure<IReadOnlyList<CartDiscountSuggestionResponse>>(targetPreviewResult.Error);
        }

        IReadOnlyDictionary<Guid, CartPricePreviewResult> targetPreviews = IndexPreviews(targetPreviewResult.Value);
        CandidateSaving[] preliminary = targets
            .Select(target => CandidateSaving.FromPreview(
                target,
                currentPreviews.GetValueOrDefault(target.Candidate.ItemId),
                targetPreviews.GetValueOrDefault(target.Candidate.ItemId)))
            .OrderByDescending(item => item.PreviewIncrementalSavingsMinorUnits)
            .ThenBy(item => item.AdditionalSpendMinorUnits)
            .Take(99)
            .ToArray();
        if (preliminary.Length == 0)
        {
            return Array.Empty<CartDiscountSuggestionResponse>();
        }

        Candidate[] currentCandidates = candidates.Where(candidate => candidate.IsExisting).ToArray();
        string[] coupons = ParseCoupons(scope.CouponCodes);
        if (currentCandidates.Length == 0)
        {
            return Array.Empty<CartDiscountSuggestionResponse>();
        }

        var baselineKey = Guid.NewGuid();
        DiscountQuoteAlternative[] alternatives =
        [
            new DiscountQuoteAlternative(
                baselineKey,
                currentCandidates.Select(candidate => ToQuoteLine(candidate)).ToArray()),
            .. preliminary.Select(item => new DiscountQuoteAlternative(
                item.Candidate.ItemId,
                BuildAlternativeLines(currentCandidates, item.Target)))
        ];
        Result<IReadOnlyList<DiscountQuoteAlternativeResult>> quoteResult =
            await discounts.QuoteAlternativesAsync(
                scope.CustomerId,
                audience.Value.CustomerCategoryIds,
                audience.Value.StoreCategoryIds,
                coupons,
                alternatives,
                request.BearerToken,
                cancellationToken,
                request.PaymentMethodId);
        if (quoteResult.IsFailure)
        {
            return Result.Failure<IReadOnlyList<CartDiscountSuggestionResponse>>(quoteResult.Error);
        }

        var quotes = quoteResult.Value.ToDictionary(item => item.Key, item => item.Quote);
        if (!quotes.TryGetValue(baselineKey, out CheckoutDiscountQuote? baselineQuote))
        {
            return Result.Failure<IReadOnlyList<CartDiscountSuggestionResponse>>(
                OrderingErrors.DiscountQuoteFailed);
        }

        CandidateSaving[] ranked = preliminary
            .Where(item => quotes.ContainsKey(item.Candidate.ItemId))
            .Select(item => item.WithQuote(quotes[item.Candidate.ItemId], baselineQuote))
            .Where(item => item.IncrementalSavingsMinorUnits > 0)
            .OrderByDescending(item => item.IncrementalSavingsMinorUnits)
            .ThenByDescending(item => item.SavingsRate)
            .ThenBy(item => item.AdditionalSpendMinorUnits)
            .ToArray();

        var available = new List<CandidateSaving>(SuggestionCount);
        foreach (CandidateSaving item in ranked)
        {
            Result<decimal> stock = await inventory.GetAvailableAsync(
                item.Target.Offer.ProductId,
                scope.StoreId,
                item.Target.Offer.VendorBranchId,
                request.BearerToken,
                cancellationToken);
            if (stock.IsSuccess && stock.Value >= item.TargetQuantity)
            {
                available.Add(item);
                if (available.Count == SuggestionCount)
                {
                    break;
                }
            }
        }

        IReadOnlyDictionary<Guid, CatalogProductLookupItem> names = await catalogProducts.GetByIdsAsync(
            available.Select(item => item.Target.Offer.ProductId).Distinct().ToArray(),
            request.BearerToken,
            cancellationToken);
        string cartRowVersion = Convert.ToBase64String(scope.RowVersion);
        CartDiscountSuggestionResponse[] response = available.Select(item =>
        {
            names.TryGetValue(item.Target.Offer.ProductId, out CatalogProductLookupItem? product);
            return new CartDiscountSuggestionResponse(
                item.Candidate.IsExisting ? item.Candidate.ItemId : Guid.Empty,
                item.Target.Offer.VendorProductId,
                item.Target.Offer.ProductId,
                product?.Name ?? item.Candidate.Facts.ProductName,
                product?.Sku ?? item.Candidate.Facts.ProductSku,
                item.Target.Offer.VendorId,
                item.Target.Offer.VendorBranchId,
                item.Candidate.CurrentQuantity,
                item.TargetQuantity,
                item.TargetQuantity - item.Candidate.CurrentQuantity,
                item.Candidate.UnitPriceMinorUnits,
                item.DiscountPercent,
                item.IncrementalSavingsMinorUnits,
                item.FinalPriceMinorUnits,
                item.AdditionalSpendMinorUnits,
                Math.Max(1, item.Candidate.Facts.PiecesPerCarton),
                cartRowVersion);
        }).ToArray();
        LogResult(response, request.CartId, candidates.Length, stopwatch.ElapsedMilliseconds);
        return response;
    }

    private async Task<(CartScope? Scope, CurrentCartItem[] Items)> LoadCartAsync(
        GetCartDiscountSuggestionsQuery request,
        CancellationToken cancellationToken)
    {
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync();
        const string sql =
            """
            SELECT c.CustomerId, c.StoreId, c.CouponCodes, c.RowVersion
            FROM [ordering].Carts AS c
            WHERE c.Id = @CartId AND c.UserId = @ActorUserId;

            SELECT i.Id, i.ProductId, i.VendorProductId, i.Quantity
            FROM [ordering].CartItems AS i
            WHERE i.CartId = @CartId;
            """;
        await using SqlMapper.GridReader grid = await connection.QueryMultipleAsync(
            new CommandDefinition(
                sql,
                new { request.CartId, request.ActorUserId },
                cancellationToken: cancellationToken));
        CartScope? scope = await grid.ReadSingleOrDefaultAsync<CartScope>();
        CurrentCartItem[] items = scope is null ? [] : (await grid.ReadAsync<CurrentCartItem>()).ToArray();
        return (scope, items);
    }

    private async Task<Candidate?[]> LoadNewCandidatesAsync(
        Guid[] productIds,
        CartScope scope,
        string bearer,
        IReadOnlyDictionary<Guid, CatalogDiscountFacts> facts,
        CancellationToken cancellationToken)
    {
        if (productIds.Length == 0)
        {
            return [];
        }

        Result<IReadOnlyList<ResolvedProductOffer>> resolved = await pricing.ResolveProductsAsync(
            scope.CustomerId,
            scope.StoreId,
            productIds.Select(id => new ProductOfferLine(id, 1)).ToArray(),
            bearer,
            cancellationToken);
        if (resolved.IsFailure)
        {
            return [];
        }

        return resolved.Value
            .Where(item => item.Offer is not null)
            .Select(item => facts.TryGetValue(item.ProductId, out CatalogDiscountFacts? fact)
                ? CreateCandidate(item.Offer!, Guid.NewGuid(), 0, fact)
                : null)
            .ToArray();
    }

    private async Task<Candidate?> LoadExistingCandidateAsync(
        CurrentCartItem item,
        CartScope scope,
        string bearer,
        IReadOnlyDictionary<Guid, CatalogDiscountFacts> facts,
        CancellationToken cancellationToken)
    {
        Result<VerifiedQuote> resolved = await pricing.ResolveAsync(
            item.VendorProductId,
            item.Quantity,
            scope.CustomerId,
            scope.StoreId,
            bearer,
            cancellationToken);
        return resolved.IsFailure || !facts.TryGetValue(item.ProductId, out CatalogDiscountFacts? fact)
            ? null
            : CreateCandidate(resolved.Value, item.Id, item.Quantity, fact);
    }

    private static Candidate? CreateCandidate(
        VerifiedQuote offer,
        Guid itemId,
        int currentQuantity,
        CatalogDiscountFacts facts)
    {
        Result<int> quantity = CartPricing.RoundToPack(
            Math.Max(currentQuantity,
                Math.Max(1, Math.Max(facts.MinOrderQuantity, offer.OfferMinimumQuantity))),
            facts.PackSize);
        Result<long> unitPrice = CartPricing.ToMinorUnits(offer.SellPrice, offer.Currency);
        if (quantity.IsFailure
            || unitPrice.IsFailure
            || facts.MaxOrderQuantity > 0 && quantity.Value > facts.MaxOrderQuantity)
        {
            return null;
        }

        return new Candidate(itemId, offer, facts, currentQuantity, quantity.Value, unitPrice.Value);
    }

    private async Task<Result<IReadOnlyList<CartPricePreviewResult>>> PreviewAsync(
        IReadOnlyList<Candidate> candidates,
        CustomerDiscountFacts audience,
        CartScope scope,
        string bearer,
        CancellationToken cancellationToken) =>
        await discounts.PreviewPricesAsync(
            scope.CustomerId,
            audience.CustomerCategoryIds,
            audience.StoreCategoryIds,
            candidates.Select(candidate => new CartPricePreviewLine(
                candidate.Offer.ProductId,
                TaxInclusivePricing.NetMinorUnits(
                    candidate.UnitPriceMinorUnits,
                    candidate.Facts.TaxPercent),
                candidate.Quantity,
                Math.Max(1, candidate.Facts.PiecesPerCarton),
                candidate.Facts.CategoryIds,
                candidate.Offer.VendorId,
                candidate.ItemId)).ToArray(),
            bearer,
            cancellationToken);

    private async Task<Result<IReadOnlyList<CartPricePreviewResult>>> PreviewTargetsAsync(
        IReadOnlyList<CandidateTarget> targets,
        CustomerDiscountFacts audience,
        CartScope scope,
        string bearer,
        CancellationToken cancellationToken) =>
        await discounts.PreviewPricesAsync(
            scope.CustomerId,
            audience.CustomerCategoryIds,
            audience.StoreCategoryIds,
            targets.Select(target => new CartPricePreviewLine(
                target.Offer.ProductId,
                TaxInclusivePricing.NetMinorUnits(
                    target.UnitPriceMinorUnits,
                    target.Candidate.Facts.TaxPercent),
                target.TargetQuantity,
                Math.Max(1, target.Candidate.Facts.PiecesPerCarton),
                target.Candidate.Facts.CategoryIds,
                target.Offer.VendorId,
                target.Candidate.ItemId)).ToArray(),
            bearer,
            cancellationToken);

    private async Task<CandidateTarget?> RepriceTargetAsync(
        CandidateTargetPlan plan,
        CartScope scope,
        string bearer,
        SemaphoreSlim remoteGate,
        CancellationToken cancellationToken)
    {
        await remoteGate.WaitAsync(cancellationToken);
        try
        {
            Result<VerifiedQuote> quote = await pricing.ResolveAsync(
                plan.Candidate.Offer.VendorProductId,
                plan.TargetQuantity,
                scope.CustomerId,
                scope.StoreId,
                bearer,
                cancellationToken);
            if (quote.IsFailure)
            {
                return null;
            }

            Result quantity = CartPricing.ValidateQuantity(
                plan.Candidate.Facts,
                quote.Value,
                plan.TargetQuantity);
            Result<long> unitPrice = CartPricing.ToMinorUnits(
                quote.Value.SellPrice,
                quote.Value.Currency);
            return quantity.IsFailure || unitPrice.IsFailure
                ? null
                : new CandidateTarget(
                    plan.Candidate,
                    quote.Value,
                    plan.TargetQuantity,
                    unitPrice.Value);
        }
        finally
        {
            remoteGate.Release();
        }
    }

    private void LogResult(
        CartDiscountSuggestionResponse[] response,
        Guid cartId,
        int candidateCount,
        long elapsedMilliseconds)
    {
        if (logger.IsEnabled(LogLevel.Information))
        {
            logger.LogInformation(
                "Generated {SuggestionCount} customer-benefit suggestions from {CandidateCount} candidates for cart {CartId} in {ElapsedMilliseconds} ms",
                response.Length,
                candidateCount,
                cartId,
                elapsedMilliseconds);
        }
    }

    private static Dictionary<Guid, CartPricePreviewResult> IndexPreviews(
        IReadOnlyList<CartPricePreviewResult> previews) =>
        previews
            .Where(item => item.ItemId != Guid.Empty)
            .GroupBy(item => item.ItemId)
            .ToDictionary(group => group.Key, group => group.First());

    private static DiscountQuoteLine ToQuoteLine(Candidate candidate) =>
        ToQuoteLine(candidate, candidate.CurrentQuantity);

    private static DiscountQuoteLine ToQuoteLine(Candidate candidate, int quantity) =>
        new(
            candidate.ItemId,
            candidate.Offer.ProductId,
            candidate.Offer.VendorId,
            quantity,
            TaxInclusivePricing.NetMinorUnits(
                candidate.UnitPriceMinorUnits,
                candidate.Facts.TaxPercent),
            Math.Max(1, candidate.Facts.PiecesPerCarton),
            candidate.Facts.CategoryIds,
            candidate.Offer.VendorBranchId);

    private static DiscountQuoteLine ToQuoteLine(CandidateTarget target) =>
        new(
            target.Candidate.ItemId,
            target.Offer.ProductId,
            target.Offer.VendorId,
            target.TargetQuantity,
            TaxInclusivePricing.NetMinorUnits(
                target.UnitPriceMinorUnits,
                target.Candidate.Facts.TaxPercent),
            Math.Max(1, target.Candidate.Facts.PiecesPerCarton),
            target.Candidate.Facts.CategoryIds,
            target.Offer.VendorBranchId);

    private static DiscountQuoteLine[] BuildAlternativeLines(
        IReadOnlyList<Candidate> currentCandidates,
        CandidateTarget target) =>
        currentCandidates
            .Where(candidate => candidate.ItemId != target.Candidate.ItemId)
            .Select(candidate => ToQuoteLine(candidate))
            .Append(ToQuoteLine(target))
            .ToArray();

    private static string[] ParseCoupons(string? value) =>
        (value ?? string.Empty)
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Distinct(StringComparer.Ordinal)
            .ToArray();

    private sealed record CartScope(Guid CustomerId, Guid StoreId, string CouponCodes, byte[] RowVersion);

    private sealed record CurrentCartItem(Guid Id, Guid ProductId, Guid VendorProductId, int Quantity);

    private sealed record Candidate(
        Guid ItemId,
        VerifiedQuote Offer,
        CatalogDiscountFacts Facts,
        int CurrentQuantity,
        int Quantity,
        long UnitPriceMinorUnits)
    {
        internal bool IsExisting => CurrentQuantity > 0;
    }

    private sealed record CandidateTargetPlan(Candidate Candidate, int TargetQuantity);

    private sealed record CandidateTarget(
        Candidate Candidate,
        VerifiedQuote Offer,
        int TargetQuantity,
        long UnitPriceMinorUnits)
    {
        internal static CandidateTargetPlan Create(Candidate candidate, CartPricePreviewResult? preview)
        {
            int fallback = candidate.IsExisting
                ? checked(candidate.CurrentQuantity + Math.Max(1, candidate.Facts.PackSize))
                : candidate.Quantity;
            Result<int> rounded = CartPricing.RoundToPack(
                Math.Max(fallback, preview?.SuggestedQuantity ?? 0),
                candidate.Facts.PackSize);
            int target = rounded.IsSuccess ? rounded.Value : candidate.Quantity;
            if (candidate.Facts.MaxOrderQuantity > 0 && target > candidate.Facts.MaxOrderQuantity)
            {
                target = candidate.CurrentQuantity;
            }

            return new CandidateTargetPlan(candidate, target);
        }
    }

    private sealed record CandidateSaving(
        Candidate Candidate,
        CandidateTarget Target,
        int TargetQuantity,
        decimal DiscountPercent,
        long PreviewIncrementalSavingsMinorUnits,
        long IncrementalSavingsMinorUnits,
        long FinalPriceMinorUnits,
        long AdditionalSpendMinorUnits)
    {
        internal decimal SavingsRate => AdditionalSpendMinorUnits <= 0
            ? IncrementalSavingsMinorUnits
            : (decimal)IncrementalSavingsMinorUnits / AdditionalSpendMinorUnits;

        internal static CandidateSaving FromPreview(
            CandidateTarget target,
            CartPricePreviewResult? currentPreview,
            CartPricePreviewResult? targetPreview)
        {
            decimal currentPercent = target.Candidate.IsExisting
                ? Math.Clamp(currentPreview?.DiscountPercent ?? 0m, 0m, 100m)
                : 0m;
            decimal targetPercent = Math.Clamp(targetPreview?.DiscountPercent ?? 0m, 0m, 100m);
            decimal taxPercent = target.Candidate.Facts.TaxPercent;
            long currentSubtotal = checked(
                TaxInclusivePricing.NetMinorUnits(target.Candidate.UnitPriceMinorUnits, taxPercent)
                * target.Candidate.CurrentQuantity);
            long targetSubtotal = checked(
                TaxInclusivePricing.NetMinorUnits(target.UnitPriceMinorUnits, taxPercent)
                * target.TargetQuantity);
            long currentSaving = CalculateSaving(currentSubtotal, currentPercent);
            long targetSaving = CalculateSaving(targetSubtotal, targetPercent);
            return new CandidateSaving(
                target.Candidate,
                target,
                target.TargetQuantity,
                targetPercent,
                Math.Max(0, targetSaving - currentSaving),
                0,
                checked(targetSubtotal - targetSaving),
                Math.Max(0, checked(targetSubtotal - currentSubtotal)));
        }

        internal CandidateSaving WithQuote(
            CheckoutDiscountQuote targetQuote,
            CheckoutDiscountQuote baselineQuote)
        {
            CustomerBenefit benefit = CustomerBenefitPolicy.Calculate(targetQuote, baselineQuote);
            long targetLineDiscount = targetQuote.Applied
                .SelectMany(discount => discount.Allocations)
                .Where(allocation => allocation.ItemId == Candidate.ItemId)
                .Sum(allocation => allocation.AmountMinorUnits);
            long targetSubtotal = checked(
                TaxInclusivePricing.NetMinorUnits(
                    Target.UnitPriceMinorUnits,
                    Candidate.Facts.TaxPercent)
                * TargetQuantity);
            return this with
            {
                IncrementalSavingsMinorUnits = benefit.IncrementalSavingsMinorUnits,
                AdditionalSpendMinorUnits = benefit.AdditionalPayableMinorUnits,
                FinalPriceMinorUnits = Math.Max(0, targetSubtotal - targetLineDiscount)
            };
        }

        private static long CalculateSaving(long subtotal, decimal percent) =>
            decimal.ToInt64(decimal.Round(
                subtotal * percent / 100m,
                0,
                MidpointRounding.AwayFromZero));
    }
}
