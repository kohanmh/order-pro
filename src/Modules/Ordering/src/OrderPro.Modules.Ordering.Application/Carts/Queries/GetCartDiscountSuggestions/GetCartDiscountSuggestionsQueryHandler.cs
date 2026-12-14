using System.Collections.Concurrent;
using System.Diagnostics;
using System.Net.Http;
using System.Numerics;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using OrderPro.Modules.Catalog.PublicApi;
using OrderPro.Modules.Customers.PublicApi;
using OrderPro.Modules.Engagement.PublicApi;
using OrderPro.Modules.Inventory.PublicApi;
using OrderPro.Modules.Ordering.Application.Abstractions.Catalog;
using OrderPro.Modules.Ordering.Application.Abstractions.Customers;
using OrderPro.Modules.Ordering.Application.Abstractions.Engagement;
using OrderPro.Modules.Ordering.Application.Abstractions.Pricing;
using OrderPro.Modules.Ordering.Domain.Carts;
using OrderPro.Modules.Pricing.PublicApi;
using CatalogProductLookupItem = OrderPro.Modules.Ordering.Application.Abstractions.Catalog.CatalogProductLookupItem;

namespace OrderPro.Modules.Ordering.Application.Carts.Queries.GetCartDiscountSuggestions;

internal sealed class GetCartDiscountSuggestionsQueryHandler(
    IDbConnectionFactory dbConnectionFactory,
    ICatalogApi catalog,
    ICustomerApi customers,
    IPricingApi pricing,
    IEngagementApi engagement,
    IInventoryApi inventory,
    ILogger<GetCartDiscountSuggestionsQueryHandler> logger)
    : IQueryHandler<GetCartDiscountSuggestionsQuery, CartDiscountSuggestionsPageResponse>
{
    private const int SuggestionCountPerVendorBranch = DiscountSuggestionSelection.DefaultMaxSuggestions;
    private const int MaximumNewCandidates = 80;

    private Guid _pricingUserId;
    private bool _isVisitorSession;

    public async Task<Result<CartDiscountSuggestionsPageResponse>> Handle(
        GetCartDiscountSuggestionsQuery request,
        CancellationToken cancellationToken)
    {
        _pricingUserId = request.PricingUserId;
        _isVisitorSession = request.IsVisitorSession;
        try
        {
            return await BuildSuggestionsAsync(request, cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (HttpRequestException exception)
        {
            return RecoverFromOptionalDependencyFailure(exception);
        }
        catch (JsonException exception)
        {
            return RecoverFromOptionalDependencyFailure(exception);
        }
        catch (TaskCanceledException exception)
        {
            return RecoverFromOptionalDependencyFailure(exception);
        }
        catch (IOException exception)
        {
            return RecoverFromOptionalDependencyFailure(exception);
        }
        catch (OverflowException exception)
        {
            return RecoverFromOptionalDependencyFailure(exception);
        }
    }

    private async Task<Result<CartDiscountSuggestionsPageResponse>> BuildSuggestionsAsync(
        GetCartDiscountSuggestionsQuery request,
        CancellationToken cancellationToken)
    {
        var stopwatch = Stopwatch.StartNew();
        if (request.ActorUserId == Guid.Empty || request.CartId == Guid.Empty)
        {
            return Result.Failure<CartDiscountSuggestionsPageResponse>(
                CartErrors.NotFound(request.CartId));
        }

        var cartTimer = Stopwatch.StartNew();
        (CartScope? scope, CurrentCartItem[] currentItems) = await LoadCartAsync(request, cancellationToken);
        long cartMs = cartTimer.ElapsedMilliseconds;
        if (scope is null)
        {
            return Result.Failure<CartDiscountSuggestionsPageResponse>(
                CartErrors.NotFound(request.CartId));
        }

        Result<CartDiscountSuggestionsPageResponse>? branchRouting = await TryCompleteBranchRoutingAsync(
            request,
            scope,
            currentItems,
            cancellationToken);
        if (branchRouting is not null)
        {
            return branchRouting;
        }

        var buildContext = new SuggestionBuildContext(request, scope, currentItems, cartMs, stopwatch);
        (Result<CartDiscountSuggestionsPageResponse>? scopedComplete, ScopedCandidatesPrepared? scoped) =
            await PrepareScopedCandidatesAsync(buildContext, cancellationToken);
        if (scopedComplete is not null)
        {
            return scopedComplete;
        }

        (Result<CartDiscountSuggestionsPageResponse>? pricedComplete, PricedCandidatesBuilt? priced) =
            await BuildPricedCandidatesAsync(buildContext, scoped!, cancellationToken);
        if (pricedComplete is not null)
        {
            return pricedComplete;
        }

        (Result<CartDiscountSuggestionsPageResponse>? planComplete, EvaluateAndQuotePlan? plan) =
            await PlanEvaluateAndQuoteOptionsAsync(buildContext, priced!, cancellationToken);
        if (planComplete is not null)
        {
            return planComplete;
        }

        return await SelectSuggestionsAfterInventoryAsync(buildContext, plan!, cancellationToken);
    }

    private async Task<Result<CartDiscountSuggestionsPageResponse>?> TryCompleteBranchRoutingAsync(
        GetCartDiscountSuggestionsQuery request,
        CartScope scope,
        CurrentCartItem[] currentItems,
        CancellationToken cancellationToken)
    {
        if (request.VendorBranchId is null
            && currentItems.Length > 0
            && currentItems.All(item => item.VendorBranchId.HasValue))
        {
            Guid[] branchIds = [.. currentItems
                .Select(item => item.VendorBranchId!.Value)
                .Distinct()];
            if (branchIds.Length > 1)
            {
                return await BuildSuggestionsPerBranchAsync(
                    request,
                    branchIds,
                    cancellationToken);
            }
        }

        if (request.VendorBranchId is Guid requestedBranch)
        {
            if (requestedBranch == Guid.Empty)
            {
                return Result.Failure<CartDiscountSuggestionsPageResponse>(CartErrors.InvalidSuggestionBranch);
            }

            IReadOnlyList<Guid> assignedBranches = await customers.GetStoreVendorBranchIdsAsync(
                scope.StoreId, cancellationToken);
            if (!assignedBranches.Contains(requestedBranch))
            {
                return Result.Failure<CartDiscountSuggestionsPageResponse>(CartErrors.InvalidSuggestionBranch);
            }

            if (!currentItems.Any(item => item.VendorBranchId == requestedBranch))
            {
                return Result.Failure<CartDiscountSuggestionsPageResponse>(CartErrors.InvalidSuggestionBranch);
            }
        }

        return null;
    }

    private async Task<(Result<CartDiscountSuggestionsPageResponse>? Complete, ScopedCandidatesPrepared? Prepared)>
        PrepareScopedCandidatesAsync(
            SuggestionBuildContext context,
            CancellationToken cancellationToken)
    {
        GetCartDiscountSuggestionsQuery request = context.Request;
        CartScope scope = context.Scope;
        CurrentCartItem[] currentItems = context.CurrentItems;
        string[] coupons = ParseCoupons(scope.CouponCodes);

        Result<CustomerDiscountFacts> audience = await LoadAudienceAsync(
            request.ActorUserId,
            scope.CustomerId,
            scope.StoreId,
            cancellationToken);
        if (audience.IsFailure)
        {
            return (NoSuggestionsForDependencyFailure("customer-audience", audience.Error), null);
        }

        var candidateTimer = Stopwatch.StartNew();
        // Store scope comes from the server-loaded cart row, never from the
        // client, so Engagement filters candidates by this store's offers.
        Result<DiscountProductCandidates> candidateResult = await LoadProductCandidatesAsync(
            scope.CustomerId,
            audience.Value.CustomerCategoryIds,
            audience.Value.StoreCategoryIds,
            coupons,
            scope.StoreId,
            request.VendorBranchId,
            cancellationToken);
        long candidateMs = candidateTimer.ElapsedMilliseconds;
        if (candidateResult.IsFailure)
        {
            return (NoSuggestionsForDependencyFailure("discount-candidates", candidateResult.Error), null);
        }

        var existingProductIds = currentItems.Select(item => item.ProductId).ToHashSet();
        int scopedExistingCount = request.VendorBranchId is Guid activeBranchId
            ? currentItems.Count(item => item.VendorBranchId == activeBranchId)
            : currentItems.Length;
        int newCandidateLimit = Math.Max(0, Math.Min(
            MaximumNewCandidates,
            99 - scopedExistingCount));
        Guid[] candidatePool = candidateResult.Value.ProductIds
            .Where(id => id != Guid.Empty && !existingProductIds.Contains(id)
                && (request.AllowedProductIds is null || request.AllowedProductIds.Contains(id)))
            .Distinct()
            .ToArray();

        // One bulk lightweight Catalog scope check for existing lines and new
        // candidates together. New candidates that are not category-permitted
        // (or inactive/missing) are dropped here so they never consume the
        // candidate cap, full facts, quotes, or stock checks. Existing lines
        // are handled separately below: they are never silently dropped.
        Guid[] scopeCheckIds = [.. existingProductIds.Concat(candidatePool).Distinct()];
        Result<IReadOnlyList<Guid>> permittedResult = await catalog.GetPermittedProductIdsAsync(
            scopeCheckIds,
            request.ActorUserId,
            cancellationToken);
        if (permittedResult.IsFailure)
        {
            return (NoSuggestionsForDependencyFailure("catalog-permitted-scope", permittedResult.Error), null);
        }

        var permittedIds = permittedResult.Value.ToHashSet();
        CurrentCartItem[] blockedItems =
        [
            .. currentItems.Where(item => !permittedIds.Contains(item.ProductId))
        ];
        if (blockedItems.Length > 0)
        {
            // An existing line that is no longer orderable must be removed by
            // the user; suggestions are not computed against a different cart.
            if (logger.IsEnabled(LogLevel.Information))
            {
                logger.LogInformation(
                    "Discount suggestion filtering: EngagementCalls={EngagementCalls}, CandidatesReceived={CandidatesReceived}, CategoryRejected={CategoryRejected}, OfferRejected={OfferRejected}, InvalidExisting={InvalidExisting}, Suggestions={Suggestions}",
                    1, candidateResult.Value.ProductIds.Count, 0, 0, blockedItems.Length, 0);
            }

            return (CartDiscountSuggestionsPageResponse.Blocked(
            [
                .. blockedItems.Select(item => new CartDiscountSuggestionBlockedItemResponse(
                    item.Id,
                    item.ProductId))
            ]), null);
        }

        Guid[] permittedPool = [.. candidatePool.Where(permittedIds.Contains)];
        int categoryRejectedCount = candidatePool.Length - permittedPool.Length;

        // Orderability (owner vendor -> store branch -> active offer) is resolved
        // before the candidate cap, full facts, and target pricing.
        Result<(Guid[] ProductIds, IReadOnlyDictionary<Guid, ResolvedProductOffer> Offers)> offerResult =
            await ResolveNewCandidateOffersAsync(
                permittedPool, scope, request.BearerToken, newCandidateLimit,
                request.VendorBranchId, cancellationToken);
        if (offerResult.IsFailure)
        {
            return (NoSuggestionsForDependencyFailure("candidate-offers", offerResult.Error), null);
        }

        (Guid[] newProductIds, IReadOnlyDictionary<Guid, ResolvedProductOffer> newOffers) = offerResult.Value;
        int offerRejectedCount = permittedPool.Length - newProductIds.Length;
        Guid[] factProductIds = existingProductIds.Concat(newProductIds).Distinct().ToArray();
        if (factProductIds.Length == 0)
        {
            return (Empty(request, "no-permitted-offers", candidateResult.Value.ProductIds.Count,
                categoryRejectedCount, offerRejectedCount), null);
        }

        return (null, new ScopedCandidatesPrepared(
            coupons,
            audience.Value,
            candidateResult.Value,
            candidateMs,
            categoryRejectedCount,
            offerRejectedCount,
            newProductIds,
            newOffers,
            existingProductIds));
    }

    private async Task<(Result<CartDiscountSuggestionsPageResponse>? Complete, PricedCandidatesBuilt? Priced)>
        BuildPricedCandidatesAsync(
            SuggestionBuildContext context,
            ScopedCandidatesPrepared scoped,
            CancellationToken cancellationToken)
    {
        GetCartDiscountSuggestionsQuery request = context.Request;
        CartScope scope = context.Scope;
        CurrentCartItem[] currentItems = context.CurrentItems;
        Guid[] factProductIds =
        [
            .. scoped.ExistingProductIds.Concat(scoped.NewProductIds).Distinct()
        ];

        Result<IReadOnlyDictionary<Guid, CatalogDiscountFacts>> factResult =
            await LoadCatalogFactsAsync(
                factProductIds,
                scope.CustomerId,
                scope.StoreId,
                request.ActorUserId,
                cancellationToken);
        if (factResult.IsFailure)
        {
            return (NoSuggestionsForDependencyFailure("catalog-facts", factResult.Error), null);
        }

        VerifiedQuoteRequest[] currentQuoteRequests =
        [
            .. currentItems.Select(item => new VerifiedQuoteRequest(item.VendorProductId, item.Quantity)).Distinct()
        ];
        var currentQuoteTimer = Stopwatch.StartNew();
        Result<IReadOnlyList<VerifiedQuote>> currentQuoteResult = await ResolveVerifiedQuotesAsync(
            scope.CustomerId, scope.StoreId, currentQuoteRequests, request.BearerToken, cancellationToken);
        long currentQuoteMs = currentQuoteTimer.ElapsedMilliseconds;
        Dictionary<VerifiedQuoteRequest, VerifiedQuote> currentQuotes =
            currentQuoteResult.IsSuccess
            && currentQuoteResult.Value.Count == currentQuoteRequests.Length
            && !currentQuoteResult.Value.Where((quote, index) =>
                quote.VendorProductId != currentQuoteRequests[index].VendorProductId).Any()
                ? currentQuoteRequests.Zip(currentQuoteResult.Value)
                    .ToDictionary(pair => pair.First, pair => pair.Second)
                : [];
        var currentFallbackTimer = Stopwatch.StartNew();
        Candidate?[] existingLoaded = await Task.WhenAll(currentItems.Select(item =>
            LoadExistingCandidateAsync(
                item,
                scope,
                request.BearerToken,
                factResult.Value,
                currentQuotes.GetValueOrDefault(new VerifiedQuoteRequest(item.VendorProductId, item.Quantity)),
                cancellationToken)));
        long currentFallbackMs = currentFallbackTimer.ElapsedMilliseconds;
        if (existingLoaded.Any(candidate => candidate is null))
        {
            logger.LogWarning(
                "Discount suggestions failed to load one or more existing cart lines");
            return (NoSuggestionsForDependencyFailure(
                "existing-cart-lines",
                OrderingErrors.ExternalCallFailed), null);
        }

        if (request.VendorBranchId is Guid cartBranch
            && !existingLoaded.OfType<Candidate>().Any(candidate =>
                candidate.Offer.VendorBranchId == cartBranch))
        {
            return (Result.Failure<CartDiscountSuggestionsPageResponse>(CartErrors.InvalidSuggestionBranch), null);
        }

        var newCandidateTimer = Stopwatch.StartNew();
        Candidate?[] newLoaded = LoadNewCandidates(
            scoped.NewProductIds
                .Select(id => scoped.NewOffers.GetValueOrDefault(id))
                .OfType<ResolvedProductOffer>()
                .ToArray(),
            factResult.Value);
        long newCandidateMs = newCandidateTimer.ElapsedMilliseconds;

        Candidate[] candidates = existingLoaded.Concat(newLoaded).OfType<Candidate>().ToArray();
        if (candidates.Length == 0)
        {
            return (Empty(request, "no-priced-candidates", scoped.CandidateResult.ProductIds.Count,
                scoped.CategoryRejectedCount, scoped.OfferRejectedCount), null);
        }

        return (null, new PricedCandidatesBuilt(
            scoped,
            currentQuotes,
            candidates,
            currentQuoteMs,
            currentFallbackMs,
            newCandidateMs));
    }

    private async Task<(Result<CartDiscountSuggestionsPageResponse>? Complete, EvaluateAndQuotePlan? Plan)>
        PlanEvaluateAndQuoteOptionsAsync(
            SuggestionBuildContext context,
            PricedCandidatesBuilt priced,
            CancellationToken cancellationToken)
    {
        GetCartDiscountSuggestionsQuery request = context.Request;
        CartScope scope = context.Scope;
        CurrentCartItem[] currentItems = context.CurrentItems;
        ScopedCandidatesPrepared scoped = priced.Scoped;
        CustomerDiscountFacts audience = scoped.Audience;
        DiscountProductCandidates candidateResult = scoped.CandidateResult;
        int categoryRejectedCount = scoped.CategoryRejectedCount;
        int offerRejectedCount = scoped.OfferRejectedCount;
        string[] coupons = scoped.Coupons;
        Candidate[] candidates = priced.Candidates;
        Dictionary<VerifiedQuoteRequest, VerifiedQuote> currentQuotes = priced.CurrentQuotes;

        using var remoteGate = new SemaphoreSlim(8);
        var targetQuotes = new SuggestionRequestLookup<(Guid VendorProductId, int Quantity), VerifiedQuote>();

        var currentPreviewTimer = Stopwatch.StartNew();
        Result<IReadOnlyList<CartPricePreviewResult>> currentPreviewResult =
            await PreviewAsync(
                candidates,
                audience,
                scope,
                cancellationToken);
        long currentPreviewMs = currentPreviewTimer.ElapsedMilliseconds;
        if (currentPreviewResult.IsFailure)
        {
            return (NoSuggestionsForDependencyFailure("current-price-preview", currentPreviewResult.Error), null);
        }

        if (currentPreviewResult.Value.Count != candidates.Length)
        {
            return (NoSuggestionsForDependencyFailure(
                "current-price-preview",
                OrderingErrors.DiscountQuoteFailed), null);
        }

        IReadOnlyDictionary<PreviewLookupKey, CartPricePreviewResult> currentPreviews =
            IndexPreviews(currentPreviewResult.Value);
        CandidateTargetPlan[] previewPlans = candidates
            .Select((candidate, index) => CandidateTarget.Create(
                candidate,
                currentPreviewResult.Value[index]))
            .Where(target => target.TargetQuantity > target.Candidate.CurrentQuantity)
            .Where(target => request.VendorBranchId is not Guid activeBranch
                || target.Candidate.Offer.VendorBranchId == activeBranch)
            .Where(target => request.AllowedProductIds is null
                || request.AllowedProductIds.Contains(target.Candidate.Offer.ProductId))
            .ToArray();
        CandidateTargetPlan[] cartonPlans = BuildCartonVolumeTargetPlans(
            candidateResult.EffectiveCartonVolumeCandidates,
            candidates,
            request.VendorBranchId,
            request.AllowedProductIds);
        CandidateTargetPlan[] targetPlans = MergeTargetPlans(previewPlans, cartonPlans);
        ComboTargetPlan[] comboPlans = BuildComboTargetPlans(
            candidateResult.ComboCandidates,
            candidates,
            request.VendorBranchId,
            request.AllowedProductIds);
        if (targetPlans.Length == 0 && comboPlans.Length == 0)
        {
            return (Empty(request, "no-valid-targets", candidateResult.ProductIds.Count,
                categoryRejectedCount, offerRejectedCount), null);
        }

        VerifiedQuoteRequest[] quoteRequests =
        [
            .. targetPlans.Concat(comboPlans.SelectMany(plan => plan.Targets))
                .Where(plan => plan.TargetQuantity > plan.Candidate.CurrentQuantity)
                .Select(plan => new VerifiedQuoteRequest(
                    plan.Candidate.Offer.VendorProductId,
                    plan.TargetQuantity))
                .Distinct()
        ];
        int targetBatchCount = 0;
        var targetQuoteTimer = Stopwatch.StartNew();
        foreach (VerifiedQuoteRequest[] batch in quoteRequests.Chunk(500))
        {
            targetBatchCount++;
            Result<IReadOnlyList<VerifiedQuote>> batchResult = await ResolveVerifiedQuotesAsync(
                scope.CustomerId, scope.StoreId, batch, request.BearerToken, cancellationToken);
            if (batchResult.IsFailure || batchResult.Value.Count != batch.Length
                || batchResult.Value.Where((quote, index) =>
                    quote.VendorProductId != batch[index].VendorProductId).Any())
            {
                break;
            }

            for (int index = 0; index < batch.Length; index++)
            {
                targetQuotes.Seed(
                    (batch[index].VendorProductId, batch[index].Quantity),
                    batchResult.Value[index]);
            }
        }
        long targetBatchMs = targetQuoteTimer.ElapsedMilliseconds;

        var targetRepricingTimer = Stopwatch.StartNew();
        CandidateTarget?[] repricedTargets = await Task.WhenAll(targetPlans.Select(target =>
            RepriceTargetAsync(target, scope, request.BearerToken, remoteGate, targetQuotes, cancellationToken)));
        if (repricedTargets.Any(target => target is null))
        {
            logger.LogWarning(
                "Discount suggestions failed to reprice one or more target quantities");
        }

        CandidateTarget[] targets = repricedTargets.OfType<CandidateTarget>().ToArray();
        ComboCandidateTarget?[] repricedComboTargets = await Task.WhenAll(comboPlans.Select(plan =>
            RepriceComboTargetAsync(
                plan,
                scope,
                request.BearerToken,
                remoteGate,
                targetQuotes,
                cancellationToken)));
        ComboCandidateTarget[] comboTargets = repricedComboTargets
            .OfType<ComboCandidateTarget>()
            .ToArray();
        long targetRepricingMs = targetRepricingTimer.ElapsedMilliseconds;
        if (logger.IsEnabled(LogLevel.Information))
        {
            int currentFallbacks = currentItems.Count(item =>
                !currentQuotes.ContainsKey(new VerifiedQuoteRequest(item.VendorProductId, item.Quantity)));
            logger.LogInformation(
                "Discount suggestion quote fallbacks: CurrentLines={CurrentLines}, TargetQuantities={TargetQuantities}",
                currentFallbacks, targetQuotes.LoadCount);
        }
        if (targets.Length == 0 && comboTargets.Length == 0)
        {
            return (NoSuggestionsForDependencyFailure(
                "candidate-repricing",
                OrderingErrors.PricingQuoteFailed), null);
        }

        var targetPreviewTimer = Stopwatch.StartNew();
        Result<IReadOnlyList<CartPricePreviewResult>> targetPreviewResult = targets.Length == 0
            ? Result.Success<IReadOnlyList<CartPricePreviewResult>>([])
            : await PreviewTargetsAsync(
                targets,
                audience,
                scope,
                cancellationToken);
        long targetPreviewMs = targetPreviewTimer.ElapsedMilliseconds;
        if (targetPreviewResult.IsFailure)
        {
            return (NoSuggestionsForDependencyFailure("target-price-preview", targetPreviewResult.Error), null);
        }

        if (targetPreviewResult.Value.Count != targets.Length)
        {
            return (NoSuggestionsForDependencyFailure(
                "target-price-preview",
                OrderingErrors.DiscountQuoteFailed), null);
        }

        CandidateSaving[] preliminary = targets
            .Select((target, index) => CandidateSaving.FromPreview(
                target,
                LookupPreview(
                    currentPreviews,
                    target.Candidate.ItemId,
                    target.Candidate.Quantity),
                targetPreviewResult.Value[index]))
            .Concat(comboTargets.Select(CandidateSaving.FromCombo))
            .OrderBy(item => item.AdditionalPurchaseMinorUnits)
            .ThenByDescending(item => item.PreviewIncrementalSavingsMinorUnits)
            .ThenBy(item => item.Key)
            .ToArray();
        if (preliminary.Length == 0)
        {
            return (Empty(request, "no-preview-benefit", candidateResult.ProductIds.Count,
                categoryRejectedCount, offerRejectedCount), null);
        }

        Candidate[] currentCandidates = candidates.Where(candidate => candidate.IsExisting).ToArray();
        if (currentCandidates.Length == 0)
        {
            return (Empty(request, "no-baseline-cart-lines", candidateResult.ProductIds.Count,
                categoryRejectedCount, offerRejectedCount), null);
        }

        var baselineKey = Guid.NewGuid();
        DiscountQuoteAlternative[] alternatives =
        [
            new DiscountQuoteAlternative(
                baselineKey,
                currentCandidates.Select(candidate => ToQuoteLine(candidate)).ToArray()),
            .. preliminary.Select(item => new DiscountQuoteAlternative(
                item.Key,
                BuildAlternativeLines(currentCandidates, item.Targets)))
        ];
        (DiscountQuoteAlternative[] distinctAlternatives, IReadOnlyDictionary<Guid, Guid> quoteKeys) =
            DiscountSuggestionQuoteDeduplication.Deduplicate(alternatives);
        var alternativeQuoteTimer = Stopwatch.StartNew();
        Result<IReadOnlyList<DiscountQuoteAlternativeResult>> quoteResult =
            await QuoteAlternativesAsync(
                scope.CustomerId,
                audience.CustomerCategoryIds,
                audience.StoreCategoryIds,
                coupons,
                distinctAlternatives,
                request.PaymentMethodId,
                cancellationToken);
        long alternativeQuoteMs = alternativeQuoteTimer.ElapsedMilliseconds;
        if (quoteResult.IsFailure)
        {
            return (NoSuggestionsForDependencyFailure("discount-alternatives", quoteResult.Error), null);
        }

        var distinctQuotes = quoteResult.Value
            .GroupBy(item => item.Key)
            .ToDictionary(group => group.Key, group => group.First().Quote);
        var quotes = quoteKeys
            .Where(pair => distinctQuotes.ContainsKey(pair.Value))
            .ToDictionary(pair => pair.Key, pair => distinctQuotes[pair.Value]);
        if (!quotes.TryGetValue(baselineKey, out CheckoutDiscountQuote? baselineQuote))
        {
            return (NoSuggestionsForDependencyFailure(
                "discount-baseline",
                OrderingErrors.DiscountQuoteFailed), null);
        }

        CandidateSaving[] quoted = preliminary
            .Where(item => quotes.ContainsKey(item.Key))
            .Select(item => item.WithQuote(
                quotes[item.Key],
                baselineQuote,
                currentCandidates))
            .Where(item => item.IncrementalSavingsMinorUnits > 0)
            .Where(item => item.IsConfirmedForIntendedDiscount())
            .OrderBy(item => item.AdditionalPurchaseMinorUnits)
            .ThenByDescending(item => item.IncrementalSavingsMinorUnits)
            .ThenBy(item => item.Key)
            .ToArray();

        return (null, new EvaluateAndQuotePlan(
            priced,
            targets,
            preliminary,
            quoted,
            currentCandidates,
            targetBatchCount,
            targetBatchMs,
            targetQuotes.LoadCount,
            targetRepricingMs,
            currentPreviewMs,
            targetPreviewMs,
            alternativeQuoteMs,
            distinctAlternatives.Length));
    }

    private async Task<Result<CartDiscountSuggestionsPageResponse>> SelectSuggestionsAfterInventoryAsync(
        SuggestionBuildContext context,
        EvaluateAndQuotePlan plan,
        CancellationToken cancellationToken)
    {
        GetCartDiscountSuggestionsQuery request = context.Request;
        CartScope scope = context.Scope;
        CurrentCartItem[] currentItems = context.CurrentItems;
        Stopwatch stopwatch = context.Stopwatch;
        long cartMs = context.CartMs;
        PricedCandidatesBuilt priced = plan.Priced;
        ScopedCandidatesPrepared scoped = priced.Scoped;
        DiscountProductCandidates candidateResult = scoped.CandidateResult;
        int categoryRejectedCount = scoped.CategoryRejectedCount;
        int offerRejectedCount = scoped.OfferRejectedCount;
        Candidate[] candidates = priced.Candidates;
        Dictionary<VerifiedQuoteRequest, VerifiedQuote> currentQuotes = priced.CurrentQuotes;
        CandidateSaving[] quoted = plan.Quoted;
        CandidateSaving[] preliminary = plan.Preliminary;
        Candidate[] currentCandidates = plan.CurrentCandidates;
        CandidateTarget[] targets = plan.Targets;

        var stockTimer = Stopwatch.StartNew();
        StockLookup availableStock = await LoadAvailableStockAsync(
                scope.StoreId,
            quoted.SelectMany(item => RequiredStockKeys(item, currentCandidates)).Distinct().ToArray(),
                cancellationToken);
        long stockMs = stockTimer.ElapsedMilliseconds;

        var purchasable = new List<CandidateSaving>();
        int stockRejectedCount = 0;
        int stockLookupFailedCount = 0;
        foreach (CandidateSaving item in quoted)
        {
            if (request.VendorBranchId is Guid activeBranch
                && item.Target.Offer.VendorBranchId != activeBranch)
            {
                continue;
            }

            StockCheckOutcome stockCheck = EvaluateStock(item, currentCandidates, availableStock);
            if (stockCheck == StockCheckOutcome.Available)
            {
                purchasable.Add(item);
            }
            else if (stockCheck == StockCheckOutcome.Insufficient)
            {
                stockRejectedCount++;
            }
            else
            {
                stockLookupFailedCount++;
            }
        }

        // Keep every confirmed quote until after stock; then pick the nearest
        // purchasable carton tier per discount+branch so a sold-out nearer step
        // can fall through without promoting a farther tier while a nearer one exists.
        IReadOnlyDictionary<(Guid DiscountId, Guid VendorBranchId), decimal>
            nearestPurchasableTierByDiscountBranch =
                DiscountSuggestionSelection.NearestPurchasableCartonShares(
                    purchasable.Select(item => (
                        item.Target.CartonDiscountId,
                        item.Target.Offer.VendorBranchId,
                        item.Target.TargetCartonShare)));

        CandidateSaving[] confirmed = purchasable
            .Where(item => DiscountSuggestionSelection.IsNearestPurchasableCartonTier(
                item.Target.CartonDiscountId,
                item.Target.Offer.VendorBranchId,
                item.Target.TargetCartonShare,
                nearestPurchasableTierByDiscountBranch))
            .GroupBy(item => DiscountSuggestionDeduplicationPolicy.Key(
                item.Targets.Select(target => new DiscountSuggestionTargetIdentity(
                    target.Offer.VendorProductId,
                    target.Candidate.CurrentQuantity,
                    target.TargetQuantity))))
            .Select(group =>
            {
                CandidateSaving[] ranked =
                [
                    .. group
                        .OrderBy(item => item.AdditionalPurchaseGrossMinorUnits)
                        .ThenByDescending(item => item.IncrementalSavingsGrossMinorUnits)
                        .ThenBy(item => item.Key)
                ];
                CandidateSaving first = ranked[0];
                CartDiscountSuggestionReasonResponse[] reasons = ranked
                    .SelectMany(item => item.Reasons)
                    .GroupBy(reason => (reason.Type, reason.DiscountId))
                    .Select(reasonGroup => reasonGroup.First())
                    .ToArray();
                return first with { Reasons = reasons };
            })
            .ToArray();

        IReadOnlyList<CandidateSaving> available = DiscountSuggestionSelection.TakeNextTierThenIndependent(
            confirmed,
            item => item.SuggestionKind,
            item => item.Target.CartonDiscountId ?? item.ReasonDiscountId,
            item => item.AdditionalPurchaseGrossMinorUnits,
            item => item.IncrementalSavingsGrossMinorUnits,
            item => Math.Max(0, item.TargetQuantity - item.Candidate.CurrentQuantity),
            item => item.Key,
            SuggestionCountPerVendorBranch,
            out int finalCapRejectedCount);

        IReadOnlyDictionary<Guid, CatalogProductLookupItem> names = await LoadProductNamesAsync(
            available.Select(item => item.Target.Offer.ProductId).Distinct().ToArray(),
            cancellationToken);
        string cartRowVersion = Convert.ToBase64String(scope.RowVersion);
        CartDiscountSuggestionResponse[] response = available.Select(item =>
        {
            names.TryGetValue(item.Target.Offer.ProductId, out CatalogProductLookupItem? product);
            return new CartDiscountSuggestionResponse(
                item.Key,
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
                item.AdditionalPurchaseMinorUnits,
                Math.Max(0, item.Candidate.Facts.PiecesPerCarton),
                cartRowVersion,
                item.Benefits.Select(benefit => new CartDiscountSuggestionBenefitResponse(
                    benefit.ProductId,
                    benefit.ProductName,
                    benefit.DiscountPercent,
                    benefit.DiscountAmountMinorUnits,
                    benefit.DiscountNames)).ToArray(),
                item.Targets
                    .Where(target => target.TargetQuantity != target.Candidate.CurrentQuantity)
                    .Select(target => new CartDiscountSuggestionActionResponse(
                        target.Offer.ProductId,
                        target.Candidate.Facts.ProductName,
                        target.Offer.VendorProductId,
                        target.Candidate.CurrentQuantity,
                        target.TargetQuantity,
                        target.TargetQuantity - target.Candidate.CurrentQuantity))
                    .ToArray(),
                item.Reasons,
                item.SuggestionKind,
                item.AdditionalPurchaseGrossMinorUnits,
                item.IncrementalSavingsGrossMinorUnits,
                item.CartPayableDeltaGrossMinorUnits,
                item.ExistingLinesIncrementalSavingsGrossMinorUnits,
                item.NewItemsDiscountGrossMinorUnits,
                item.AmountsIncludeTax);
        }).ToArray();
        if (logger.IsEnabled(LogLevel.Information))
        {
            int currentFallbacks = currentItems.Count(item =>
                !currentQuotes.ContainsKey(new VerifiedQuoteRequest(item.VendorProductId, item.Quantity)));
            logger.LogInformation(
                "Discount suggestion stages: TotalMs={TotalMs}, CartMs={CartMs}, CandidateMs={CandidateMs}, CandidateCount={CandidateCount}, NewProductCount={NewProductCount}, CurrentQuoteBatches={CurrentQuoteBatches}, CurrentQuoteMs={CurrentQuoteMs}, CurrentQuoteFallbacks={CurrentQuoteFallbacks}, CurrentFallbackMs={CurrentFallbackMs}, NewCandidateBatchMs={NewCandidateBatchMs}, TargetQuoteBatches={TargetQuoteBatches}, TargetBatchMs={TargetBatchMs}, TargetQuoteFallbacks={TargetQuoteFallbacks}, TargetRepricingMs={TargetRepricingMs}, CurrentPreviewCalls={CurrentPreviewCalls}, CurrentPreviewMs={CurrentPreviewMs}, TargetPreviewCalls={TargetPreviewCalls}, TargetPreviewMs={TargetPreviewMs}, AlternativeQuoteCalls={AlternativeQuoteCalls}, AlternativeCount={AlternativeCount}, AlternativeQuoteMs={AlternativeQuoteMs}, StockMs={StockMs}, Suggestions={Suggestions}",
                stopwatch.ElapsedMilliseconds, cartMs, scoped.CandidateMs, candidates.Length,
                scoped.NewProductIds.Length, 1, priced.CurrentQuoteMs, currentFallbacks,
                priced.CurrentFallbackMs, priced.NewCandidateMs, plan.TargetBatchCount, plan.TargetBatchMs,
                plan.TargetQuoteLoadCount,
                plan.TargetRepricingMs,
                1, plan.CurrentPreviewMs, targets.Length == 0 ? 0 : 1,
                plan.TargetPreviewMs,
                1, plan.DistinctAlternativeCount, plan.AlternativeQuoteMs, stockMs, response.Length);
        }
        if (logger.IsEnabled(LogLevel.Information))
        {
            logger.LogInformation(
                "Discount suggestion filtering: EngagementCalls={EngagementCalls}, CandidatesReceived={CandidatesReceived}, CategoryRejected={CategoryRejected}, OfferRejected={OfferRejected}, InvalidExisting={InvalidExisting}, Suggestions={Suggestions}",
                1, candidateResult.ProductIds.Count, categoryRejectedCount, offerRejectedCount, 0, response.Length);
            if (request.VendorBranchId is Guid measuredBranch)
            {
                logger.LogInformation(
                    "Branch discount suggestion summary: BranchId={BranchId}, CandidateCount={CandidateCount}, CategoryRejected={CategoryRejected}, OfferOrCapRejected={OfferOrCapRejected}, PricedOptions={PricedOptions}, StockRejected={StockRejected}, StockLookupFailed={StockLookupFailed}, FinalCapRejected={FinalCapRejected}, Suggestions={Suggestions}, TotalMs={TotalMs}",
                    measuredBranch, candidateResult.ProductIds.Count, categoryRejectedCount,
                    offerRejectedCount, preliminary.Length, stockRejectedCount, stockLookupFailedCount, finalCapRejectedCount,
                    response.Length, stopwatch.ElapsedMilliseconds);
            }
        }
        return CartDiscountSuggestionsPageResponse.Ok(response);
    }

    private async Task<Result<CartDiscountSuggestionsPageResponse>> BuildSuggestionsPerBranchAsync(
        GetCartDiscountSuggestionsQuery request,
        IReadOnlyList<Guid> branchIds,
        CancellationToken cancellationToken)
    {
        Result<CartDiscountSuggestionsPageResponse>[] results = await Task.WhenAll(
            branchIds.Select(branchId => BuildBranchSuggestionsSafeAsync(
                request with { VendorBranchId = branchId },
                cancellationToken)));

        Result<CartDiscountSuggestionsPageResponse> merged =
            MergeBranchSuggestionPages(results, branchIds);
        if (merged.IsSuccess
            && merged.Value.FailedVendorBranchIds.Count > 0
            && merged.Value.Status != CartDiscountSuggestionsPageResponse.StatusUnavailable)
        {
            logger.LogWarning(
                "Discount suggestions kept healthy branches after sibling failures. FailedBranchCount={FailedBranchCount}",
                merged.Value.FailedVendorBranchIds.Count);
        }

        return merged;
    }

    /// <summary>
    /// Keeps ok/blocked pages from healthy branches when siblings are unavailable or failed.
    /// </summary>
    internal static Result<CartDiscountSuggestionsPageResponse> MergeBranchSuggestionPages(
        IReadOnlyList<Result<CartDiscountSuggestionsPageResponse>> results,
        IReadOnlyList<Guid>? branchIds = null)
    {
        var usable = new List<Result<CartDiscountSuggestionsPageResponse>>();
        var failedBranchIds = new List<Guid>();
        for (int index = 0; index < results.Count; index++)
        {
            Result<CartDiscountSuggestionsPageResponse> result = results[index];
            if (result.IsSuccess
                && result.Value.Status != CartDiscountSuggestionsPageResponse.StatusUnavailable)
            {
                usable.Add(result);
                continue;
            }

            if (branchIds is not null && index < branchIds.Count)
            {
                failedBranchIds.Add(branchIds[index]);
            }
        }

        if (usable.Count == 0)
        {
            if (results.Any(result => result.IsFailure))
            {
                return results.First(result => result.IsFailure);
            }

            return CartDiscountSuggestionsPageResponse.Unavailable([.. failedBranchIds]);
        }

        CartDiscountSuggestionResponse[] mergedSuggestions =
        [
            .. usable.SelectMany(result => result.Value.Suggestions)
        ];
        CartDiscountSuggestionResponse[] suggestions =
        [
            .. DiscountSuggestionSelection.TakeNextTierThenIndependent(
                mergedSuggestions,
                item => item.SuggestionKind,
                PlanDiscountId,
                item => item.AdditionalPurchaseGrossMinorUnits,
                item => item.IncrementalSavingsGrossMinorUnits,
                item => Math.Max(0, item.SuggestedQuantity),
                item => item.SuggestionId,
                DiscountSuggestionSelection.DefaultMaxSuggestions,
                out _)
        ];
        CartDiscountSuggestionBlockedItemResponse[] blockedItems =
        [
            .. usable.SelectMany(result => result.Value.BlockedItems)
        ];
        Guid[] failed = [.. failedBranchIds];
        if (suggestions.Length > 0)
        {
            return new CartDiscountSuggestionsPageResponse(
                CartDiscountSuggestionsPageResponse.StatusOk,
                suggestions,
                blockedItems,
                failed);
        }

        return blockedItems.Length > 0
            ? CartDiscountSuggestionsPageResponse.Blocked(blockedItems, failed)
            : CartDiscountSuggestionsPageResponse.Ok([], failed);
    }

    /// <summary>
    /// Prefer the next-tier / carton plan id over whichever applied reason happens to sort first.
    /// </summary>
    internal static Guid? PlanDiscountId(CartDiscountSuggestionResponse item)
    {
        if (item.Reasons is not { Count: > 0 })
        {
            return null;
        }

        CartDiscountSuggestionReasonResponse? nextTier = item.Reasons.FirstOrDefault(reason =>
            string.Equals(reason.Type, CartDiscountSuggestionReasonTypes.NextTier, StringComparison.Ordinal)
            && reason.DiscountId is Guid);
        return nextTier?.DiscountId ?? item.Reasons[0].DiscountId;
    }

    private async Task<Result<CartDiscountSuggestionsPageResponse>> BuildBranchSuggestionsSafeAsync(
        GetCartDiscountSuggestionsQuery request,
        CancellationToken cancellationToken)
    {
        try
        {
            return await BuildSuggestionsAsync(request, cancellationToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException
            || !cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning(
                exception,
                "Discount suggestions recovered from an optional dependency failure. BranchId={BranchId}",
                request.VendorBranchId);
            return CartDiscountSuggestionsPageResponse.Unavailable();
        }
    }

    private CartDiscountSuggestionsPageResponse Empty(
        GetCartDiscountSuggestionsQuery request,
        string stage,
        int candidateCount,
        int categoryRejected,
        int offerRejected)
    {
        if (request.VendorBranchId is Guid branchId && logger.IsEnabled(LogLevel.Information))
        {
            logger.LogInformation(
                "Branch discount suggestions empty: BranchId={BranchId}, Stage={Stage}, CandidateCount={CandidateCount}, CategoryRejected={CategoryRejected}, OfferOrCapRejected={OfferOrCapRejected}",
                branchId, stage, candidateCount, categoryRejected, offerRejected);
        }
        return CartDiscountSuggestionsPageResponse.Ok([]);
    }

    private Result<CartDiscountSuggestionsPageResponse> NoSuggestionsForDependencyFailure(
        string stage,
        Error error)
    {
        logger.LogWarning(
            "Discount suggestions returned no results because stage {Stage} failed. Error: {ErrorCode}",
            stage,
            error.Code);
        return CartDiscountSuggestionsPageResponse.Unavailable();
    }

    private Result<CartDiscountSuggestionsPageResponse> RecoverFromOptionalDependencyFailure(
        Exception exception)
    {
        logger.LogWarning(
            "Discount suggestions recovered from an optional dependency failure: {ExceptionType}",
            exception.GetType().Name);
        return CartDiscountSuggestionsPageResponse.Unavailable();
    }

    private async Task<IReadOnlyDictionary<Guid, CatalogProductLookupItem>> LoadProductNamesAsync(
        IReadOnlyList<Guid> productIds,
        CancellationToken cancellationToken)
    {
        Guid[] ids = [.. productIds.Where(id => id != Guid.Empty).Distinct()];
        if (ids.Length == 0)
        {
            return new Dictionary<Guid, CatalogProductLookupItem>();
        }

        return (await catalog.LookupProductDisplaysAsync(ids, cancellationToken))
            .Where(item => item.Id != Guid.Empty)
            .GroupBy(item => item.Id)
            .ToDictionary(
                group => group.Key,
                group =>
                {
                    CatalogProductDisplayLookup item = group.First();
                    return new CatalogProductLookupItem(
                        item.Id,
                        item.Name,
                        item.Sku,
                        item.Unit,
                        item.DisplayUnit);
                });
    }

    private async Task<Result<CustomerDiscountFacts>> LoadAudienceAsync(
        Guid actorUserId,
        Guid customerId,
        Guid storeId,
        CancellationToken cancellationToken)
    {
        CustomerDiscountAudienceLookup lookup = await customers.GetDiscountAudienceAsync(
            actorUserId,
            customerId,
            storeId,
            delegated: false,
            cancellationToken);
        if (!lookup.Succeeded || lookup.Audience is null)
        {
            return Result.Failure<CustomerDiscountFacts>(OrderingErrors.CustomerFactsFailed);
        }

        CustomerDiscountAudience audience = lookup.Audience;
        return new CustomerDiscountFacts(
            audience.CustomerId,
            audience.StoreId,
            audience.CustomerCategoryIds,
            audience.StoreCategoryIds,
            audience.AllowedPaymentMethodIds,
            audience.AllowedDeliveryMethodIds,
            audience.DeliveryAddressSnapshot,
            audience.RecipientName,
            audience.RecipientPhone,
            audience.CustomerName,
            audience.StoreName,
            audience.CustomerNationalCode,
            audience.CustomerEconomicCode,
            audience.CustomerAddress,
            audience.CustomerPostalCode,
            audience.StoreAddress);
    }

    private async Task<Result<IReadOnlyDictionary<Guid, CatalogDiscountFacts>>> LoadCatalogFactsAsync(
        IReadOnlyList<Guid> productIds,
        Guid customerId,
        Guid storeId,
        Guid actorUserId,
        CancellationToken cancellationToken)
    {
        if (storeId == Guid.Empty)
        {
            return Result.Failure<IReadOnlyDictionary<Guid, CatalogDiscountFacts>>(
                OrderingErrors.CatalogStoreRequired);
        }

        Result<IReadOnlyList<CatalogProductDiscountFacts>> facts =
            await catalog.GetProductDiscountFactsManyAsync(
                productIds,
                customerId,
                storeId,
                actorUserId,
                cancellationToken);
        if (facts.IsFailure)
        {
            return Result.Failure<IReadOnlyDictionary<Guid, CatalogDiscountFacts>>(facts.Error);
        }

        return facts.Value
            .GroupBy(item => item.ProductId)
            .ToDictionary(group => group.Key, group => MapCatalogFacts(group.First()));
    }

    private static CatalogDiscountFacts MapCatalogFacts(CatalogProductDiscountFacts facts) =>
        new(
            facts.ProductId,
            facts.ProductName,
            facts.ProductSku,
            facts.Unit,
            facts.MinOrderQuantity,
            facts.MaxOrderQuantity,
            facts.PackSize,
            facts.PiecesPerCarton,
            facts.TaxPercent,
            facts.CategoryIds,
            facts.AllowedPaymentMethodIds,
            facts.AllowedDeliveryMethodIds);

    private async Task<(CartScope? Scope, CurrentCartItem[] Items)> LoadCartAsync(
        GetCartDiscountSuggestionsQuery request,
        CancellationToken cancellationToken)
    {
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
        const string sql =
            """
            SELECT c.CustomerId, c.StoreId, c.CouponCodes, c.RowVersion
            FROM [ordering].Carts AS c
            WHERE c.Id = @CartId AND c.UserId = @ActorUserId;

            SELECT i.Id, i.ProductId, i.VendorProductId, i.VendorBranchId, i.Quantity
            FROM [ordering].CartItems AS i
            WHERE i.CartId = @CartId
                AND (@VendorBranchId IS NULL OR i.VendorBranchId = @VendorBranchId);
            """;
        await using SqlMapper.GridReader grid = await connection.QueryMultipleAsync(
            new CommandDefinition(
                sql,
                new { request.CartId, request.ActorUserId, request.VendorBranchId },
                cancellationToken: cancellationToken));
        CartScope? scope = await grid.ReadSingleOrDefaultAsync<CartScope>();
        CurrentCartItem[] items = scope is null ? [] : (await grid.ReadAsync<CurrentCartItem>()).ToArray();
        return (scope, items);
    }

    private async Task<Result<(Guid[] ProductIds, IReadOnlyDictionary<Guid, ResolvedProductOffer> Offers)>>
        ResolveNewCandidateOffersAsync(
            Guid[] candidatePool,
        CartScope scope,
        string bearer,
            int limit,
        Guid? vendorBranchId,
        CancellationToken cancellationToken)
    {
        var offers = new Dictionary<Guid, ResolvedProductOffer>();
        var orderable = new List<Guid>();
        if (candidatePool.Length == 0 || limit <= 0)
        {
            return (orderable.ToArray(), offers);
        }

        foreach (Guid[] chunk in candidatePool.Chunk(100))
        {
            Result<IReadOnlyList<PricingResolvedProductOffer>> resolved = await pricing.ResolveProductOffersAsync(
            scope.CustomerId,
            scope.StoreId,
                chunk.Select(id => new PricingProductOfferLine(id, 1)).ToArray(),
            bearer,
                _pricingUserId,
                _isVisitorSession,
            cancellationToken);
        if (resolved.IsFailure)
        {
                return Result.Failure<(Guid[], IReadOnlyDictionary<Guid, ResolvedProductOffer>)>(
                    resolved.Error);
            }

            foreach (PricingResolvedProductOffer item in resolved.Value)
            {
                ResolvedProductOffer mapped = Map(item);
                if (mapped.Offer is null || offers.ContainsKey(mapped.ProductId)
                    || vendorBranchId is Guid branch && mapped.Offer.VendorBranchId != branch)
                {
                    continue;
                }

                offers[mapped.ProductId] = mapped;
                orderable.Add(mapped.ProductId);
                if (orderable.Count >= limit)
                {
                    return (orderable.ToArray(), offers);
                }
            }
        }

        return (orderable.ToArray(), offers);
    }

    private static Candidate?[] LoadNewCandidates(
        IReadOnlyList<ResolvedProductOffer> resolved,
        IReadOnlyDictionary<Guid, CatalogDiscountFacts> facts) =>
        resolved
            .Where(item => item.Offer is not null)
            .Select(item => facts.TryGetValue(item.ProductId, out CatalogDiscountFacts? fact)
                ? CreateCandidate(item.Offer!, Guid.NewGuid(), 0, fact)
                : null)
            .ToArray();

    private async Task<Candidate?> LoadExistingCandidateAsync(
        CurrentCartItem item,
        CartScope scope,
        string bearer,
        IReadOnlyDictionary<Guid, CatalogDiscountFacts> facts,
        VerifiedQuote? batchQuote,
        CancellationToken cancellationToken)
    {
        Result<VerifiedQuote> resolved = batchQuote is not null
            ? Result.Success(batchQuote)
            : await ResolveVerifiedQuoteAsync(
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
                Math.Max(1, CartPricing.EffectiveMinimumQuantity(facts, offer))),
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
        CancellationToken cancellationToken) =>
        await PreviewPricesAsync(
            scope.CustomerId,
            audience.CustomerCategoryIds,
            audience.StoreCategoryIds,
            candidates.Select(candidate => new CartPricePreviewLine(
                candidate.Offer.ProductId,
                TaxInclusivePricing.NetMinorUnits(
                    candidate.UnitPriceMinorUnits,
                    candidate.Facts.TaxPercent),
                candidate.Quantity,
                candidate.Facts.PiecesPerCarton,
                candidate.Facts.CategoryIds,
                candidate.Offer.VendorId,
                candidate.ItemId)).ToArray(),
            cancellationToken);

    private async Task<Result<IReadOnlyList<CartPricePreviewResult>>> PreviewTargetsAsync(
        IReadOnlyList<CandidateTarget> targets,
        CustomerDiscountFacts audience,
        CartScope scope,
        CancellationToken cancellationToken) =>
        await PreviewPricesAsync(
            scope.CustomerId,
            audience.CustomerCategoryIds,
            audience.StoreCategoryIds,
            targets.Select(target => new CartPricePreviewLine(
                target.Offer.ProductId,
                TaxInclusivePricing.NetMinorUnits(
                    target.UnitPriceMinorUnits,
                    target.Candidate.Facts.TaxPercent),
                target.TargetQuantity,
                target.Candidate.Facts.PiecesPerCarton,
                target.Candidate.Facts.CategoryIds,
                target.Offer.VendorId,
                target.Candidate.ItemId)).ToArray(),
            cancellationToken);

    private async Task<Result<DiscountProductCandidates>> LoadProductCandidatesAsync(
        Guid customerId,
        IReadOnlyList<Guid> customerCategories,
        IReadOnlyList<Guid> storeCategories,
        IReadOnlyList<string> coupons,
        Guid storeId,
        Guid? vendorBranchId,
        CancellationToken cancellationToken)
    {
        EngagementAmazingCandidatesResult loaded = await engagement.GetAmazingProductCandidatesAsync(
            customerId,
            customerCategories,
            storeCategories,
            coupons,
            storeId,
            vendorBranchId,
            page: 1,
            pageSize: 100,
            cancellationToken);
        if (!loaded.Succeeded)
        {
            return Result.Failure<DiscountProductCandidates>(OrderingErrors.DiscountQuoteFailed);
        }

        return new DiscountProductCandidates(
            loaded.ProductIds,
            [
                .. loaded.ComboCandidates.Select(candidate => new DiscountComboCandidate(
                    candidate.DiscountId,
                    candidate.Name,
                    [
                        .. candidate.Products.Select(product =>
                            new DiscountComboProductRequirement(
                                product.ProductId, product.Quantity, product.IsRequired, product.IsExact))
                    ],
                    candidate.MinimumDistinctProducts,
                    candidate.MaximumDistinctProducts))
            ],
            [
                .. loaded.CartonVolumeCandidates.Select(candidate => new DiscountCartonVolumeCandidate(
                    candidate.DiscountId,
                    candidate.Name,
                    candidate.ProductIds,
                    [
                        .. candidate.Tiers.Select(tier => new DiscountCartonVolumeTier(
                            tier.MinQuantity,
                            tier.MaxQuantity,
                            tier.MinAmount,
                            tier.Value))
                    ],
                    candidate.IsPercentReward))
            ]);
    }

    private async Task<Result<IReadOnlyList<CartPricePreviewResult>>> PreviewPricesAsync(
        Guid customerId,
        IReadOnlyList<Guid> customerCategories,
        IReadOnlyList<Guid> storeCategories,
        IReadOnlyList<CartPricePreviewLine> lines,
        CancellationToken cancellationToken) =>
        await DiscountSuggestionPreviewBatching.ExecuteAsync(
            lines,
            async (batch, ct) =>
            {
                EngagementCartPricingResult priced = await engagement.PreviewCartPricesAsync(
                    customerId,
                    customerCategories,
                    storeCategories,
                    [
                        .. batch.Select(line => new EngagementCartPriceLine(
                            line.ItemId,
                            line.ProductId,
                            line.VendorId,
                            line.Quantity,
                            line.UnitPriceMinorUnits,
                            line.PiecesPerCarton,
                            line.CategoryIds,
                            CorrelationId: line.CorrelationId))
                    ],
                    ct);
                if (!priced.Succeeded)
                {
                    return Result.Failure<IReadOnlyList<CartPricePreviewResult>>(
                        OrderingErrors.DiscountQuoteFailed);
                }

                return Result.Success<IReadOnlyList<CartPricePreviewResult>>(
                [
                    .. priced.Previews.Select(item => new CartPricePreviewResult(
                        item.ProductId,
                        item.DiscountPercent,
                        item.SuggestedQuantity,
                        item.ItemId,
                        item.LineDiscountAmountMinorUnits,
                        item.FinalPriceMinorUnits,
                        item.MaxMarginPercent,
                        item.Quantity,
                        item.CorrelationId))
                ]);
            },
            stage =>
            {
                if (!logger.IsEnabled(LogLevel.Information) && stage.ErrorCode is null)
                {
                    return;
                }

                if (stage.ErrorCode is null)
                {
                    logger.LogInformation(
                        "Discount suggestion preview stage: SourceOptions={SourceOptions}, UniqueLines={UniqueLines}, BatchCount={BatchCount}, ElapsedMs={ElapsedMs}",
                        stage.SourceOptionCount,
                        stage.UniqueLineCount,
                        stage.BatchCount,
                        stage.ElapsedMilliseconds);
                    return;
                }

                logger.LogWarning(
                    "Discount suggestion preview stage failed: SourceOptions={SourceOptions}, UniqueLines={UniqueLines}, BatchCount={BatchCount}, FailedBatchSize={FailedBatchSize}, ElapsedMs={ElapsedMs}, ErrorCode={ErrorCode}",
                    stage.SourceOptionCount,
                    stage.UniqueLineCount,
                    stage.BatchCount,
                    stage.FailedBatchSize,
                    stage.ElapsedMilliseconds,
                    stage.ErrorCode);
            },
            cancellationToken);

    private async Task<Result<IReadOnlyList<DiscountQuoteAlternativeResult>>> QuoteAlternativesAsync(
        Guid customerId,
        IReadOnlyList<Guid> customerCategories,
        IReadOnlyList<Guid> storeCategories,
        IReadOnlyList<string> coupons,
        IReadOnlyList<DiscountQuoteAlternative> alternatives,
        Guid? paymentMethodId,
        CancellationToken cancellationToken)
    {
        EngagementQuoteAlternativesResult quoted = await engagement.QuoteCartAlternativesAsync(
            customerId,
            customerCategories,
            storeCategories,
            coupons,
            [
                .. alternatives.Select(alternative => new EngagementQuoteAlternative(
                    alternative.Key,
                    [
                        .. alternative.Lines.Select(line => new EngagementCartPriceLine(
                            line.ItemId,
                            line.ProductId,
                            line.VendorId,
                            line.Quantity,
                            line.UnitPriceMinorUnits,
                            line.PiecesPerCarton,
                            line.CategoryIds,
                            line.VendorBranchId))
                    ]))
            ],
            paymentMethodId,
            cancellationToken);
        if (!quoted.Succeeded)
        {
            return Result.Failure<IReadOnlyList<DiscountQuoteAlternativeResult>>(
                OrderingErrors.DiscountQuoteFailed);
        }

        return Result.Success<IReadOnlyList<DiscountQuoteAlternativeResult>>(
        [
            .. quoted.Alternatives.Select(item => new DiscountQuoteAlternativeResult(
                item.Key,
                MapQuote(item.Quote)))
        ]);
    }

    private static CheckoutDiscountQuote MapQuote(EngagementCartQuote quote) =>
        new(
            quote.SubtotalMinorUnits,
            quote.DiscountMinorUnits,
            quote.TotalMinorUnits,
            [
                .. quote.Applied.Select(applied => new AppliedCheckoutDiscount(
                    applied.DiscountId,
                    applied.Name,
                    applied.Code,
                    applied.AmountMinorUnits,
                    applied.ReservedQuantity,
                    [
                        .. applied.Allocations.Select(allocation =>
                            new DiscountAllocation(allocation.ItemId, allocation.AmountMinorUnits))
                    ],
                    applied.AppliedTierPercent,
                    applied.AppliedTierFixedAmountMinorUnits))
            ]);

    private async Task<StockLookup> LoadAvailableStockAsync(
        Guid storeId,
        IReadOnlyCollection<(Guid ProductId, Guid VendorBranchId)> products,
        CancellationToken cancellationToken)
    {
        var quantities = new Dictionary<(Guid ProductId, Guid VendorBranchId), decimal>();
        var failedKeys = new HashSet<(Guid ProductId, Guid VendorBranchId)>();
        foreach ((Guid productId, Guid vendorBranchId) in products.Distinct())
        {
            Result<decimal> result = await inventory.GetAvailableQuantityAsync(
                productId,
                storeId,
                vendorBranchId,
                cancellationToken);
            if (result.IsSuccess)
            {
                quantities[(productId, vendorBranchId)] = result.Value;
            }
            else
            {
                failedKeys.Add((productId, vendorBranchId));
            }
        }

        return new StockLookup(quantities, failedKeys);
    }

    private static IEnumerable<(Guid ProductId, Guid VendorBranchId)> RequiredStockKeys(
        CandidateSaving item,
        IReadOnlyList<Candidate> currentCandidates)
    {
        var targetItemIds = item.Targets.Select(target => target.Candidate.ItemId).ToHashSet();
        foreach (CandidateTarget target in item.Targets)
        {
            yield return (target.Offer.ProductId, target.Offer.VendorBranchId);
        }

        foreach (Candidate other in currentCandidates.Where(candidate => !targetItemIds.Contains(candidate.ItemId)))
        {
            yield return (other.Offer.ProductId, other.Offer.VendorBranchId);
        }
    }

    private static StockCheckOutcome EvaluateStock(
        CandidateSaving item,
        IReadOnlyList<Candidate> currentCandidates,
        StockLookup availableStock)
    {
        var targetItemIds = item.Targets.Select(target => target.Candidate.ItemId).ToHashSet();
        var requiredByKey = new Dictionary<(Guid ProductId, Guid VendorBranchId), long>();

        void AddRequired((Guid ProductId, Guid VendorBranchId) key, long quantity) =>
            requiredByKey[key] = requiredByKey.GetValueOrDefault(key) + quantity;

        foreach (CandidateTarget target in item.Targets)
        {
            AddRequired((target.Offer.ProductId, target.Offer.VendorBranchId), target.TargetQuantity);
        }

        foreach (Candidate other in currentCandidates.Where(candidate => !targetItemIds.Contains(candidate.ItemId)))
        {
            AddRequired((other.Offer.ProductId, other.Offer.VendorBranchId), other.CurrentQuantity);
        }

        foreach (((Guid ProductId, Guid VendorBranchId) key, long required) in requiredByKey)
        {
            if (availableStock.FailedKeys.Contains(key))
            {
                return StockCheckOutcome.LookupFailed;
            }

            if (!availableStock.Quantities.TryGetValue(key, out decimal stock) || stock < required)
            {
                return StockCheckOutcome.Insufficient;
            }
        }

        return StockCheckOutcome.Available;
    }

    private sealed record StockLookup(
        IReadOnlyDictionary<(Guid ProductId, Guid VendorBranchId), decimal> Quantities,
        IReadOnlySet<(Guid ProductId, Guid VendorBranchId)> FailedKeys);

    private enum StockCheckOutcome
    {
        Available,
        Insufficient,
        LookupFailed
    }

    private async Task<Result<IReadOnlyList<VerifiedQuote>>> ResolveVerifiedQuotesAsync(
        Guid customerId,
        Guid storeId,
        IReadOnlyList<VerifiedQuoteRequest> items,
        string bearer,
        CancellationToken cancellationToken)
    {
        Result<IReadOnlyList<PricingVerifiedOffer>> offers = await pricing.ResolveVerifiedOffersAsync(
            customerId,
            storeId,
            [.. items.Select(item => new PricingVerifiedOfferRequest(item.VendorProductId, item.Quantity))],
            bearer,
            _pricingUserId,
            _isVisitorSession,
            cancellationToken);
        return offers.IsFailure
            ? Result.Failure<IReadOnlyList<VerifiedQuote>>(offers.Error)
            : Result.Success<IReadOnlyList<VerifiedQuote>>([.. offers.Value.Select(Map)]);
    }

    private async Task<Result<VerifiedQuote>> ResolveVerifiedQuoteAsync(
        Guid vendorProductId,
        int quantity,
        Guid customerId,
        Guid? storeId,
        string bearer,
        CancellationToken cancellationToken)
    {
        Result<PricingVerifiedOffer> offer = await pricing.ResolveVerifiedOfferAsync(
            vendorProductId,
            quantity,
            customerId,
            storeId,
            bearer,
            _pricingUserId,
            _isVisitorSession,
            cancellationToken);
        return offer.IsFailure
            ? Result.Failure<VerifiedQuote>(offer.Error)
            : Result.Success(Map(offer.Value));
    }

    private static ResolvedProductOffer Map(PricingResolvedProductOffer offer) =>
        new(offer.ProductId, offer.RequestedQuantity, offer.Offer is null ? null : Map(offer.Offer), offer.SkipReason);

    private static VerifiedQuote Map(PricingVerifiedOffer quote) =>
        new(
            quote.VendorProductId,
            quote.ProductId,
            quote.VendorId,
            quote.VendorBranchId,
            quote.PriceId,
            quote.SellPrice,
            quote.UnitCost,
            quote.PricingSource,
            quote.PricingReference,
            quote.VendorName,
            quote.Currency,
            quote.PricedAtUtc,
            quote.ValidFromUtc,
            quote.ValidUntilUtc,
            quote.OfferMinimumQuantity,
            quote.SupportedPaymentMethodIds,
            quote.SupportedDeliveryMethodIds);

    private async Task<CandidateTarget?> RepriceTargetAsync(
        CandidateTargetPlan plan,
        CartScope scope,
        string bearer,
        SemaphoreSlim remoteGate,
        SuggestionRequestLookup<(Guid VendorProductId, int Quantity), VerifiedQuote> targetQuotes,
        CancellationToken cancellationToken)
    {
        await remoteGate.WaitAsync(cancellationToken);
        try
        {
            Result<VerifiedQuote> quote = await targetQuotes.GetAsync(
                (plan.Candidate.Offer.VendorProductId, plan.TargetQuantity),
                () => ResolveVerifiedQuoteAsync(
                    plan.Candidate.Offer.VendorProductId,
                    plan.TargetQuantity,
                    scope.CustomerId,
                    scope.StoreId,
                    bearer,
                    cancellationToken));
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
                    unitPrice.Value,
                    plan.CartonDiscountId,
                    plan.CartonDiscountName,
                    plan.CurrentCartonShare,
                    plan.TargetCartonShare,
                    plan.TierPercent,
                    plan.TierFixedAmountMinorUnits);
        }
        finally
        {
            remoteGate.Release();
        }
    }

    private async Task<ComboCandidateTarget?> RepriceComboTargetAsync(
        ComboTargetPlan plan,
        CartScope scope,
        string bearer,
        SemaphoreSlim remoteGate,
        SuggestionRequestLookup<(Guid VendorProductId, int Quantity), VerifiedQuote> targetQuotes,
        CancellationToken cancellationToken)
    {
        CandidateTarget?[] repriced = await Task.WhenAll(plan.Targets.Select(target =>
            target.TargetQuantity == target.Candidate.CurrentQuantity
                ? Task.FromResult<CandidateTarget?>(new CandidateTarget(
                    target.Candidate, target.Candidate.Offer,
                    target.TargetQuantity, target.Candidate.UnitPriceMinorUnits))
                : RepriceTargetAsync(target, scope, bearer, remoteGate, targetQuotes, cancellationToken)));
        return repriced.Any(target => target is null)
            ? null
            : new ComboCandidateTarget(
                plan.DiscountId,
                plan.Name,
                repriced.OfType<CandidateTarget>().ToArray(),
                plan.AlternativeKey);
    }

    private readonly record struct PreviewLookupKey(Guid ItemId, int Quantity);

    private static Dictionary<PreviewLookupKey, CartPricePreviewResult> IndexPreviews(
        IReadOnlyList<CartPricePreviewResult> previews)
    {
        var indexed = new Dictionary<PreviewLookupKey, CartPricePreviewResult>(previews.Count);
        foreach (CartPricePreviewResult preview in previews)
        {
            if (preview.ItemId == Guid.Empty)
            {
                continue;
            }

            indexed.TryAdd(new PreviewLookupKey(preview.ItemId, preview.Quantity), preview);
        }

        return indexed;
    }

    private static CartPricePreviewResult? LookupPreview(
        IReadOnlyDictionary<PreviewLookupKey, CartPricePreviewResult> previews,
        Guid itemId,
        int quantity) =>
        previews.GetValueOrDefault(new PreviewLookupKey(itemId, quantity));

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
            candidate.Facts.PiecesPerCarton,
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
            target.Candidate.Facts.PiecesPerCarton,
            target.Candidate.Facts.CategoryIds,
            target.Offer.VendorBranchId);

    private static DiscountQuoteLine[] BuildAlternativeLines(
        IReadOnlyList<Candidate> currentCandidates,
        IReadOnlyList<CandidateTarget> targets)
    {
        var targetItemIds = targets.Select(target => target.Candidate.ItemId).ToHashSet();
        return currentCandidates
            .Where(candidate => !targetItemIds.Contains(candidate.ItemId))
            .Select(candidate => ToQuoteLine(candidate))
            .Concat(targets.Select(ToQuoteLine))
            .ToArray();
    }

    private static CandidateTargetPlan[] MergeTargetPlans(
        IReadOnlyList<CandidateTargetPlan> previewPlans,
        IReadOnlyList<CandidateTargetPlan> cartonPlans)
    {
        return previewPlans
            .Concat(cartonPlans)
            .Where(plan => plan.TargetQuantity > plan.Candidate.CurrentQuantity)
            .GroupBy(plan => new
            {
                plan.Candidate.ItemId,
                plan.TargetQuantity,
                plan.CartonDiscountId
            })
            .Select(group => group
                .OrderByDescending(plan => plan.CartonDiscountId.HasValue)
                .First())
            .OrderBy(plan => plan.TargetQuantity)
            .ThenBy(plan => plan.Candidate.ItemId)
            .ToArray();
    }

    internal static CandidateTargetPlan[] BuildCartonVolumeTargetPlans(
        IReadOnlyList<DiscountCartonVolumeCandidate> cartonCandidates,
        IReadOnlyList<Candidate> candidates,
        Guid? vendorBranchId,
        IReadOnlySet<Guid>? allowedProductIds)
    {
        if (cartonCandidates.Count == 0)
        {
            return [];
        }

        var plans = new List<CandidateTargetPlan>();
        IEnumerable<IGrouping<(Guid VendorId, Guid VendorBranchId), Candidate>> scopes = candidates
            .Where(candidate => vendorBranchId is not Guid branch || candidate.Offer.VendorBranchId == branch)
            .GroupBy(candidate => (candidate.Offer.VendorId, candidate.Offer.VendorBranchId));
        foreach (IGrouping<(Guid VendorId, Guid VendorBranchId), Candidate> scope in scopes)
        {
            foreach (DiscountCartonVolumeCandidate scheme in cartonCandidates)
            {
                Candidate[] scoped =
                [
                    .. scope.Where(candidate => scheme.ProductIds.Count == 0
                        || scheme.ProductIds.Contains(candidate.Offer.ProductId))
                ];
                if (scoped.Length > 0)
                {
                    AddCartonVolumeTargetPlans(plans, scheme, scoped, allowedProductIds);
                }
            }
        }

        return plans
            .GroupBy(plan => new
            {
                plan.Candidate.ItemId,
                plan.TargetQuantity,
                plan.CartonDiscountId
            })
            .Select(group => group.First())
            .OrderBy(plan => plan.TargetQuantity)
            .ThenBy(plan => plan.Candidate.ItemId)
            .ToArray();
    }

    private static void AddCartonVolumeTargetPlans(
        List<CandidateTargetPlan> plans,
        DiscountCartonVolumeCandidate scheme,
        Candidate[] scoped,
        IReadOnlySet<Guid>? allowedProductIds)
    {
        Candidate[] existing = [.. scoped.Where(candidate => candidate.IsExisting)];
        (BigInteger shareNum, BigInteger shareDen) = PositiveFractionMath.Sum(
            existing.Select(item => (item.CurrentQuantity, item.Facts.PiecesPerCarton)));

        DiscountCartonVolumeTier[] nextTiers = scheme.Tiers
            .Where(tier => tier.MinQuantity is > 0
                && PositiveFractionMath.Compare(shareNum, shareDen, tier.MinQuantity.Value) < 0)
            .OrderBy(tier => tier.MinQuantity)
            .ThenBy(tier => tier.MinAmount)
            .ToArray();

        decimal currentShare = PositiveFractionMath.ToDisplayDecimal(shareNum, shareDen, 1000);
        foreach (DiscountCartonVolumeTier nextTier in nextTiers)
        {
            if (nextTier.MinQuantity is not decimal targetShare)
            {
                continue;
            }

            foreach (Candidate candidate in scoped)
            {
                int piecesPerCarton = candidate.Facts.PiecesPerCarton;
                if (piecesPerCarton <= 0
                    || allowedProductIds is not null && !allowedProductIds.Contains(candidate.Offer.ProductId))
                {
                    continue;
                }

                // Keep all reachable tiers until the final quote and stock
                // validation. A higher tier must not discard a nearer one.
                (BigInteger otherNum, BigInteger otherDen) = PositiveFractionMath.Sum(
                    existing.Where(item => item.ItemId != candidate.ItemId)
                        .Select(item => (item.CurrentQuantity, item.Facts.PiecesPerCarton)));
                int? piecesNeeded = PositiveFractionMath.UnitsToReachMinimum(
                    otherNum, otherDen, targetShare, piecesPerCarton);
                if (piecesNeeded is null || piecesNeeded.Value <= candidate.CurrentQuantity)
                {
                    continue;
                }

                int target = DiscountSuggestionTargetPolicy.Resolve(
                    candidate.IsExisting,
                    candidate.CurrentQuantity,
                    candidate.Quantity,
                    Math.Max(candidate.Quantity, piecesNeeded.Value),
                    candidate.Facts.PackSize,
                    candidate.Facts.MaxOrderQuantity);
                if (target <= candidate.CurrentQuantity)
                {
                    continue;
                }

                PositiveFractionMath.Add(ref otherNum, ref otherDen, target, piecesPerCarton);
                if (PositiveFractionMath.Compare(otherNum, otherDen, targetShare) < 0
                    || nextTier.MaxQuantity is decimal maxShare
                        && PositiveFractionMath.Compare(otherNum, otherDen, maxShare) > 0)
                {
                    continue;
                }

                decimal? tierPercent = scheme.IsPercentReward ? nextTier.Value : null;
                long? tierFixedAmount = scheme.IsPercentReward
                    ? null
                    : checked((long)decimal.Round(nextTier.Value, 0, MidpointRounding.AwayFromZero));
                plans.Add(new CandidateTargetPlan(
                    candidate,
                    target,
                    scheme.DiscountId,
                    scheme.Name,
                    currentShare,
                    targetShare,
                    tierPercent,
                    tierFixedAmount));
            }
        }
    }

    private static ComboTargetPlan[] BuildComboTargetPlans(
        IReadOnlyList<DiscountComboCandidate> comboCandidates,
        IReadOnlyList<Candidate> candidates,
        Guid? vendorBranchId = null,
        IReadOnlySet<Guid>? allowedProductIds = null)
    {
        var candidatesByProductId = candidates
            .GroupBy(candidate => candidate.Offer.ProductId)
            .ToDictionary(group => group.Key, group => group.First());
        var plans = new List<ComboTargetPlan>();
        foreach (DiscountComboCandidate combo in comboCandidates)
        {
            if (combo.MinimumDistinctProducts.HasValue)
            {
                plans.AddRange(BuildConditionalComboPlans(combo, candidates, vendorBranchId, allowedProductIds));
                continue;
            }

            var targets = new List<CandidateTargetPlan>(combo.Products.Count);
            bool valid = true;
            bool changed = false;
            foreach (DiscountComboProductRequirement requirement in combo.Products)
            {
                if (!candidatesByProductId.TryGetValue(requirement.ProductId, out Candidate? candidate))
                {
                    valid = false;
                    break;
                }

                int targetQuantity = requirement.Quantity;
                if (targetQuantity == 0)
                {
                    targetQuantity = candidate.CurrentQuantity > 0
                        ? candidate.CurrentQuantity
                        : candidate.Quantity;
                }
                if (targetQuantity < candidate.CurrentQuantity
                    || targetQuantity <= 0
                    || candidate.Facts.MaxOrderQuantity > 0
                        && targetQuantity > candidate.Facts.MaxOrderQuantity)
                {
                    valid = false;
                    break;
                }

                if (targetQuantity != candidate.CurrentQuantity
                    && vendorBranchId is Guid branch
                    && candidate.Offer.VendorBranchId != branch)
                {
                    valid = false;
                    break;
                }
                if (targetQuantity != candidate.CurrentQuantity
                    && allowedProductIds is not null
                    && !allowedProductIds.Contains(candidate.Offer.ProductId))
                {
                    valid = false;
                    break;
                }
                changed |= targetQuantity != candidate.CurrentQuantity;
                targets.Add(new CandidateTargetPlan(candidate, targetQuantity));
            }

            if (valid && changed && targets.Count > 1)
            {
                plans.Add(new ComboTargetPlan(combo.DiscountId, combo.Name, targets));
            }
        }

        return plans.ToArray();
    }

    private static IEnumerable<ComboTargetPlan> BuildConditionalComboPlans(
        DiscountComboCandidate combo,
        IReadOnlyList<Candidate> candidates,
        Guid? vendorBranchId,
        IReadOnlySet<Guid>? allowedProductIds)
    {
        ILookup<Guid, Candidate> candidatesByProduct = candidates.ToLookup(candidate => candidate.Offer.ProductId);
        Guid[] branches = vendorBranchId is Guid branch
            ? [branch]
            : [.. candidates.Select(candidate => candidate.Offer.VendorBranchId).Distinct()];
        foreach (Guid branchId in branches)
        {
            var requiredTargets = new List<CandidateTargetPlan>();
            var optionalTargets = new List<CandidateTargetPlan>();
            int present = 0;
            bool missingRequired = false;
            foreach (DiscountComboProductRequirement product in combo.Products)
            {
                IEnumerable<Candidate> productCandidates = candidatesByProduct[product.ProductId];
                long actual = productCandidates.Sum(candidate => (long)candidate.CurrentQuantity);
                if (actual == product.Quantity || !product.IsExact && actual > product.Quantity)
                {
                    present++;
                    continue;
                }

                CandidateTargetPlan? target = actual < product.Quantity
                    && (allowedProductIds is null || allowedProductIds.Contains(product.ProductId))
                    ? FindComboPurchaseTarget(product, productCandidates, actual, branchId)
                    : null;
                if (product.IsRequired && target is null)
                {
                    missingRequired = true;
                    break;
                }

                if (target is not null)
                {
                    (product.IsRequired ? requiredTargets : optionalTargets).Add(target);
                }
            }

            int afterRequired = present + requiredTargets.Count;
            int needed = Math.Max(0, combo.MinimumDistinctProducts.GetValueOrDefault() - afterRequired);
            if (missingRequired || afterRequired > combo.MaximumDistinctProducts.GetValueOrDefault(int.MaxValue)
                || needed > optionalTargets.Count || needed == 0 && requiredTargets.Count == 0)
            {
                continue;
            }

            CandidateTargetPlan[] orderedOptional = optionalTargets
                .OrderBy(item => (decimal)item.Candidate.UnitPriceMinorUnits * (item.TargetQuantity - item.Candidate.CurrentQuantity))
                .ThenBy(item => item.Candidate.Offer.ProductId)
                .ToArray();
            // Quote and check stock for alternatives in the existing batches.
            int variantCount = needed == 0 ? 1 : Math.Min(orderedOptional.Length, 8);
            for (int offset = 0; offset < variantCount; offset++)
            {
                CandidateTargetPlan[] changes =
                [
                    .. requiredTargets,
                    .. Enumerable.Range(offset, needed).Select(index => orderedOptional[index % orderedOptional.Length])
                ];
                yield return new ComboTargetPlan(combo.DiscountId, combo.Name, changes, Guid.NewGuid());
            }
        }
    }

    private static CandidateTargetPlan? FindComboPurchaseTarget(
        DiscountComboProductRequirement product,
        IEnumerable<Candidate> candidates,
        long actual,
        Guid branchId)
    {
        foreach (Candidate candidate in candidates.Where(item => item.Offer.VendorBranchId == branchId)
            .OrderByDescending(item => item.IsExisting).ThenBy(item => item.Offer.VendorProductId))
        {
            long exactTarget = candidate.CurrentQuantity + (long)product.Quantity - actual;
            if (exactTarget > int.MaxValue)
            {
                continue;
            }

            int minimum = CartPricing.EffectiveMinimumQuantity(candidate.Facts, candidate.Offer);
            int target = product.IsExact
                ? (int)exactTarget
                : DiscountSuggestionTargetPolicy.Resolve(
                    candidate.IsExisting, candidate.CurrentQuantity, candidate.Quantity, Math.Max((int)exactTarget, minimum),
                    candidate.Facts.PackSize, candidate.Facts.MaxOrderQuantity);
            if (target >= exactTarget && CartPricing.ValidateQuantity(candidate.Facts, candidate.Offer, target).IsSuccess)
            {
                return new CandidateTargetPlan(candidate, target);
            }
        }

        return null;
    }

    private static string[] ParseCoupons(string? value) =>
        (value ?? string.Empty)
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Distinct(StringComparer.Ordinal)
            .ToArray();

    private sealed record SuggestionBuildContext(
        GetCartDiscountSuggestionsQuery Request,
        CartScope Scope,
        CurrentCartItem[] CurrentItems,
        long CartMs,
        Stopwatch Stopwatch);

    private sealed record ScopedCandidatesPrepared(
        string[] Coupons,
        CustomerDiscountFacts Audience,
        DiscountProductCandidates CandidateResult,
        long CandidateMs,
        int CategoryRejectedCount,
        int OfferRejectedCount,
        Guid[] NewProductIds,
        IReadOnlyDictionary<Guid, ResolvedProductOffer> NewOffers,
        HashSet<Guid> ExistingProductIds);

    private sealed record PricedCandidatesBuilt(
        ScopedCandidatesPrepared Scoped,
        Dictionary<VerifiedQuoteRequest, VerifiedQuote> CurrentQuotes,
        Candidate[] Candidates,
        long CurrentQuoteMs,
        long CurrentFallbackMs,
        long NewCandidateMs);

    private sealed record EvaluateAndQuotePlan(
        PricedCandidatesBuilt Priced,
        CandidateTarget[] Targets,
        CandidateSaving[] Preliminary,
        CandidateSaving[] Quoted,
        Candidate[] CurrentCandidates,
        int TargetBatchCount,
        long TargetBatchMs,
        int TargetQuoteLoadCount,
        long TargetRepricingMs,
        long CurrentPreviewMs,
        long TargetPreviewMs,
        long AlternativeQuoteMs,
        int DistinctAlternativeCount);

    private sealed record CartScope(Guid CustomerId, Guid StoreId, string CouponCodes, byte[] RowVersion);

    private sealed record CurrentCartItem(
        Guid Id, Guid ProductId, Guid VendorProductId, Guid? VendorBranchId, int Quantity);

    internal sealed record Candidate(
        Guid ItemId,
        VerifiedQuote Offer,
        CatalogDiscountFacts Facts,
        int CurrentQuantity,
        int Quantity,
        long UnitPriceMinorUnits)
    {
        internal bool IsExisting => CurrentQuantity > 0;
    }

    internal sealed record CandidateTargetPlan(
        Candidate Candidate,
        int TargetQuantity,
        Guid? CartonDiscountId = null,
        string? CartonDiscountName = null,
        decimal? CurrentCartonShare = null,
        decimal? TargetCartonShare = null,
        decimal? TierPercent = null,
        long? TierFixedAmountMinorUnits = null);

    private sealed record ComboTargetPlan(
        Guid DiscountId,
        string Name,
        IReadOnlyList<CandidateTargetPlan> Targets,
        Guid? AlternativeKey = null);

    private sealed record CandidateTarget(
        Candidate Candidate,
        VerifiedQuote Offer,
        int TargetQuantity,
        long UnitPriceMinorUnits,
        Guid? CartonDiscountId = null,
        string? CartonDiscountName = null,
        decimal? CurrentCartonShare = null,
        decimal? TargetCartonShare = null,
        decimal? TierPercent = null,
        long? TierFixedAmountMinorUnits = null)
    {
        internal static CandidateTargetPlan Create(Candidate candidate, CartPricePreviewResult? preview)
        {
            int target = DiscountSuggestionTargetPolicy.Resolve(
                candidate.IsExisting,
                candidate.CurrentQuantity,
                candidate.Quantity,
                preview?.SuggestedQuantity ?? 0,
                candidate.Facts.PackSize,
                candidate.Facts.MaxOrderQuantity);
            return new CandidateTargetPlan(candidate, target);
        }
    }

    private sealed record ComboCandidateTarget(
        Guid DiscountId,
        string Name,
        IReadOnlyList<CandidateTarget> Targets,
        Guid? AlternativeKey = null);

    private sealed record CandidateSaving(
        Guid Key,
        Candidate Candidate,
        CandidateTarget Target,
        IReadOnlyList<CandidateTarget> Targets,
        int TargetQuantity,
        decimal DiscountPercent,
        long PreviewIncrementalSavingsMinorUnits,
        long IncrementalSavingsMinorUnits,
        long FinalPriceMinorUnits,
        long AdditionalSpendMinorUnits,
        long AdditionalPurchaseMinorUnits,
        Guid? ReasonDiscountId,
        CartDiscountSuggestionReasonResponse[] Reasons,
        IReadOnlyList<CandidateBenefit> Benefits,
        string SuggestionKind = CartDiscountSuggestionKinds.IndependentDiscount,
        long AdditionalPurchaseGrossMinorUnits = 0,
        long IncrementalSavingsGrossMinorUnits = 0,
        long CartPayableDeltaGrossMinorUnits = 0,
        long ExistingLinesIncrementalSavingsGrossMinorUnits = 0,
        long NewItemsDiscountGrossMinorUnits = 0,
        bool AmountsIncludeTax = false)
    {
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
            // Quote/suggestion identity must be unique per option in one request.
            // Cart line identity stays on Candidate.ItemId for allocations.
            return new CandidateSaving(
                Guid.NewGuid(),
                target.Candidate,
                target,
                [target],
                target.TargetQuantity,
                targetPercent,
                Math.Max(0, targetSaving - currentSaving),
                0,
                checked(targetSubtotal - targetSaving),
                Math.Max(0, checked(targetSubtotal - currentSubtotal)),
                Math.Max(0, checked(targetSubtotal - currentSubtotal)),
                target.CartonDiscountId,
                [],
                []);
        }

        internal static CandidateSaving FromCombo(ComboCandidateTarget combo)
        {
            CandidateTarget primary = combo.Targets
                .First(target => target.TargetQuantity != target.Candidate.CurrentQuantity);
            long currentSubtotal = combo.Targets.Sum(target => checked(
                TaxInclusivePricing.NetMinorUnits(
                    target.Candidate.UnitPriceMinorUnits,
                    target.Candidate.Facts.TaxPercent)
                * target.Candidate.CurrentQuantity));
            long targetSubtotal = combo.Targets.Sum(target => checked(
                TaxInclusivePricing.NetMinorUnits(
                    target.UnitPriceMinorUnits,
                    target.Candidate.Facts.TaxPercent)
                * target.TargetQuantity));
            long primarySubtotal = checked(
                TaxInclusivePricing.NetMinorUnits(
                    primary.UnitPriceMinorUnits,
                    primary.Candidate.Facts.TaxPercent)
                * primary.TargetQuantity);
            return new CandidateSaving(
                combo.AlternativeKey ?? combo.DiscountId,
                primary.Candidate,
                primary,
                combo.Targets,
                primary.TargetQuantity,
                0m,
                0,
                0,
                primarySubtotal,
                Math.Max(0, checked(targetSubtotal - currentSubtotal)),
                Math.Max(0, checked(targetSubtotal - currentSubtotal)),
                combo.DiscountId,
                [],
                []);
        }

        internal CandidateSaving WithQuote(
            CheckoutDiscountQuote targetQuote,
            CheckoutDiscountQuote baselineQuote,
            IReadOnlyList<Candidate> currentCandidates)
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
            CandidateBenefit[] benefits = BuildBenefits(targetQuote, baselineQuote, currentCandidates);
            string suggestionKind = ClassifySuggestionKind(targetQuote, baselineQuote);
            CartDiscountSuggestionReasonResponse[] reasons = BuildReasons(
                targetQuote,
                baselineQuote,
                benefits,
                suggestionKind);
            DiscountSuggestionTaxAmounts.GrossBreakdown gross = CalculateGrossAmounts(
                targetQuote,
                baselineQuote);
            return this with
            {
                DiscountPercent = targetSubtotal <= 0
                    ? 0m
                    : decimal.Round(
                        Math.Clamp(targetLineDiscount * 100m / targetSubtotal, 0m, 100m),
                        2,
                        MidpointRounding.AwayFromZero),
                IncrementalSavingsMinorUnits = benefit.IncrementalSavingsMinorUnits,
                AdditionalSpendMinorUnits = benefit.AdditionalPayableMinorUnits,
                AdditionalPurchaseMinorUnits = CalculateAdditionalPurchaseMinorUnits(),
                FinalPriceMinorUnits = Math.Max(0, targetSubtotal - targetLineDiscount),
                Reasons = reasons,
                Benefits = benefits,
                SuggestionKind = suggestionKind,
                AdditionalPurchaseGrossMinorUnits = gross.AdditionalPurchaseGrossMinorUnits,
                IncrementalSavingsGrossMinorUnits = gross.IncrementalSavingsGrossMinorUnits,
                CartPayableDeltaGrossMinorUnits = gross.CartPayableDeltaGrossMinorUnits,
                ExistingLinesIncrementalSavingsGrossMinorUnits =
                    gross.ExistingLinesIncrementalSavingsGrossMinorUnits,
                NewItemsDiscountGrossMinorUnits = gross.NewItemsDiscountGrossMinorUnits,
                AmountsIncludeTax = gross.AmountsIncludeTax
            };
        }

        private string ClassifySuggestionKind(
            CheckoutDiscountQuote targetQuote,
            CheckoutDiscountQuote baselineQuote)
        {
            (Guid ItemId, bool IsExisting, decimal TaxPercent)[] lines =
            [
                .. Targets.Select(target => (
                    target.Candidate.ItemId,
                    target.Candidate.IsExisting || target.Candidate.CurrentQuantity > 0,
                    target.Candidate.Facts.TaxPercent))
            ];
            IReadOnlyList<DiscountSuggestionKindClassifier.LineState> states =
                DiscountSuggestionKindClassifier.BuildLineStates(baselineQuote, targetQuote, lines);
            return DiscountSuggestionKindClassifier.Classify(states);
        }

        private DiscountSuggestionTaxAmounts.GrossBreakdown CalculateGrossAmounts(
            CheckoutDiscountQuote targetQuote,
            CheckoutDiscountQuote baselineQuote)
        {
            DiscountSuggestionTaxAmounts.AddedLine[] added =
            [
                .. Targets
                    .Where(target => target.TargetQuantity > target.Candidate.CurrentQuantity)
                    .Select(target => new DiscountSuggestionTaxAmounts.AddedLine(
                        target.UnitPriceMinorUnits,
                        target.TargetQuantity - target.Candidate.CurrentQuantity,
                        target.Candidate.Facts.TaxPercent))
            ];

            var baselineByItem = baselineQuote.Applied
                .SelectMany(discount => discount.Allocations)
                .GroupBy(allocation => allocation.ItemId)
                .ToDictionary(group => group.Key, group => group.Sum(item => item.AmountMinorUnits));
            var targetByItem = targetQuote.Applied
                .SelectMany(discount => discount.Allocations)
                .GroupBy(allocation => allocation.ItemId)
                .ToDictionary(group => group.Key, group => group.Sum(item => item.AmountMinorUnits));

            DiscountSuggestionTaxAmounts.DiscountDeltaLine[] deltas =
            [
                .. Targets.Select(target => new DiscountSuggestionTaxAmounts.DiscountDeltaLine(
                    target.Candidate.IsExisting || target.Candidate.CurrentQuantity > 0,
                    target.Candidate.Facts.TaxPercent,
                    baselineByItem.GetValueOrDefault(target.Candidate.ItemId),
                    targetByItem.GetValueOrDefault(target.Candidate.ItemId)))
            ];

            return DiscountSuggestionTaxAmounts.Calculate(added, deltas);
        }

        /// <summary>
        /// Carton/combo options must improve their intended discount. Savings that
        /// only come from a different applied scheme do not confirm the option.
        /// When the quote applies a different tier than planned (e.g. pack jump),
        /// the option is not treated as reaching the planned nearer tier.
        /// </summary>
        internal bool IsConfirmedForIntendedDiscount()
        {
            if (Target.CartonDiscountId is Guid cartonDiscountId)
            {
                CartDiscountSuggestionReasonResponse? reason = Reasons.FirstOrDefault(
                    item => item.DiscountId == cartonDiscountId);
                if (reason is null)
                {
                    return false;
                }

                if (Target.TierPercent is decimal plannedPercent
                    && reason.TierPercent is decimal appliedPercent
                    && plannedPercent != appliedPercent)
                {
                    return false;
                }

                if (Target.TierFixedAmountMinorUnits is long plannedFixed
                    && reason.TierFixedAmountMinorUnits is long appliedFixed
                    && plannedFixed != appliedFixed)
                {
                    return false;
                }

                return true;
            }

            if (ReasonDiscountId is Guid intendedDiscountId)
            {
                return Reasons.Any(item => item.DiscountId == intendedDiscountId);
            }

            return Reasons.Length > 0;
        }

        private long CalculateAdditionalPurchaseMinorUnits() =>
            Targets
                .Where(target => target.TargetQuantity > target.Candidate.CurrentQuantity)
                .Sum(target => checked(
                    TaxInclusivePricing.NetMinorUnits(
                        target.UnitPriceMinorUnits,
                        target.Candidate.Facts.TaxPercent)
                    * (long)(target.TargetQuantity - target.Candidate.CurrentQuantity)));

        private CartDiscountSuggestionReasonResponse[] BuildReasons(
            CheckoutDiscountQuote targetQuote,
            CheckoutDiscountQuote baselineQuote,
            IReadOnlyList<CandidateBenefit> benefits,
            string suggestionKind)
        {
            CandidateTarget[] changedTargets = Targets
                .Where(target => target.TargetQuantity > target.Candidate.CurrentQuantity)
                .ToArray();
            CartDiscountSuggestionReasonProductResponse[] existingProducts = Targets
                .Where(target => target.Candidate.CurrentQuantity > 0)
                .Select(ToReasonProduct)
                .ToArray();
            CartDiscountSuggestionReasonProductResponse[] requiredProducts = changedTargets
                .Select(ToReasonProduct)
                .ToArray();
            Guid[] benefitProductIds = benefits
                .Select(benefit => benefit.ProductId)
                .Distinct()
                .ToArray();

            var baselineAllocations = baselineQuote.Applied
                .SelectMany(discount => discount.Allocations.Select(allocation =>
                    (discount.DiscountId, allocation.ItemId, allocation.AmountMinorUnits)))
                .GroupBy(item => (item.DiscountId, item.ItemId))
                .ToDictionary(group => group.Key, group => group.Sum(item => item.AmountMinorUnits));

            return targetQuote.Applied
                .Select(discount => new
                {
                    Discount = discount,
                    IncreasedAllocations = discount.Allocations
                        .Where(allocation => allocation.AmountMinorUnits > baselineAllocations.GetValueOrDefault(
                            (discount.DiscountId, allocation.ItemId)))
                        .ToArray()
                })
                .Where(item => item.IncreasedAllocations.Length > 0)
                .Select(item =>
                {
                    bool isCarton = Target.CartonDiscountId == item.Discount.DiscountId;
                    bool isCombo = Target.CartonDiscountId is null && ReasonDiscountId == item.Discount.DiscountId;
                    // Primary kind for UI grouping; keep carton/combo as detail when they apply.
                    string type = suggestionKind == CartDiscountSuggestionKinds.NextTier
                        ? CartDiscountSuggestionReasonTypes.NextTier
                        : CartDiscountSuggestionReasonTypes.IndependentDiscount;
                    if (isCarton && suggestionKind == CartDiscountSuggestionKinds.NextTier)
                    {
                        type = CartDiscountSuggestionReasonTypes.CollectiveCondition;
                    }
                    else if (isCombo && suggestionKind == CartDiscountSuggestionKinds.NextTier)
                    {
                        type = CartDiscountSuggestionReasonTypes.BasketCombo;
                    }
                    Guid[] actualBenefitProductIds = benefits
                        .Where(benefit => item.IncreasedAllocations.Any(allocation =>
                            Targets.Any(target => target.Candidate.ItemId == allocation.ItemId
                                && target.Offer.ProductId == benefit.ProductId)))
                        .Select(benefit => benefit.ProductId)
                        .Distinct()
                        .ToArray();
                    return new CartDiscountSuggestionReasonResponse(
                        type,
                        item.Discount.DiscountId,
                        item.Discount.Name,
                        existingProducts,
                        requiredProducts,
                        actualBenefitProductIds.Length > 0 ? actualBenefitProductIds : benefitProductIds,
                        isCarton ? Target.CurrentCartonShare : null,
                        isCarton ? Target.TargetCartonShare : null,
                        isCarton ? item.Discount.AppliedTierPercent : null,
                        isCarton ? item.Discount.AppliedTierFixedAmountMinorUnits : null);
                })
                .ToArray();
        }

        private static CartDiscountSuggestionReasonProductResponse ToReasonProduct(
            CandidateTarget target) =>
            new(
                target.Offer.ProductId,
                target.Candidate.Facts.ProductName,
                target.Candidate.CurrentQuantity,
                target.TargetQuantity);

        private CandidateBenefit[] BuildBenefits(
            CheckoutDiscountQuote targetQuote,
            CheckoutDiscountQuote baselineQuote,
            IReadOnlyList<Candidate> currentCandidates)
        {
            var targetsByItemId = Targets.ToDictionary(target => target.Candidate.ItemId);
            var candidatesByItemId = currentCandidates
                .Where(candidate => !targetsByItemId.ContainsKey(candidate.ItemId))
                .Concat(Targets.Select(target => target.Candidate))
                .ToDictionary(candidate => candidate.ItemId);
            return targetQuote.Applied
                .SelectMany(discount => discount.Allocations
                    .Where(allocation => allocation.AmountMinorUnits > 0)
                    .Select(allocation => new
                    {
                        allocation.ItemId,
                        allocation.AmountMinorUnits,
                        discount.Name
                    }))
                .Where(allocation => candidatesByItemId.ContainsKey(allocation.ItemId))
                .GroupBy(allocation => allocation.ItemId)
                .Where(group => group.Sum(item => item.AmountMinorUnits)
                    > baselineQuote.Applied
                        .SelectMany(discount => discount.Allocations)
                        .Where(allocation => allocation.ItemId == group.Key)
                        .Sum(allocation => allocation.AmountMinorUnits))
                .Select(group =>
                {
                    Candidate candidate = candidatesByItemId[group.Key];
                    CandidateTarget? target = targetsByItemId.GetValueOrDefault(candidate.ItemId);
                    int quantity = target?.TargetQuantity ?? candidate.CurrentQuantity;
                    long unitPrice = target?.UnitPriceMinorUnits ?? candidate.UnitPriceMinorUnits;
                    long subtotal = checked(
                        TaxInclusivePricing.NetMinorUnits(unitPrice, candidate.Facts.TaxPercent)
                        * quantity);
                    long discountAmount = group.Sum(item => item.AmountMinorUnits);
                    decimal discountPercent = subtotal <= 0
                        ? 0m
                        : decimal.Round(
                            Math.Clamp(discountAmount * 100m / subtotal, 0m, 100m),
                            2,
                            MidpointRounding.AwayFromZero);
                    return new CandidateBenefit(
                        candidate.Offer.ProductId,
                        candidate.Facts.ProductName,
                        discountPercent,
                        discountAmount,
                        group.Select(item => item.Name)
                            .Where(name => !string.IsNullOrWhiteSpace(name))
                            .Distinct(StringComparer.Ordinal)
                            .ToArray());
                })
                .OrderByDescending(item => item.DiscountAmountMinorUnits)
                .ToArray();
        }

        private static long CalculateSaving(long subtotal, decimal percent) =>
            decimal.ToInt64(decimal.Round(
                subtotal * percent / 100m,
                0,
                MidpointRounding.AwayFromZero));
    }

    private sealed record CandidateBenefit(
        Guid ProductId,
        string ProductName,
        decimal DiscountPercent,
        long DiscountAmountMinorUnits,
        IReadOnlyList<string> DiscountNames);
}

internal sealed class SuggestionRequestLookup<TKey, TValue> where TKey : notnull
{
    private readonly ConcurrentDictionary<TKey, Lazy<Task<Result<TValue>>>> entries = new();
    private int loadCount;

    public int LoadCount => Volatile.Read(ref loadCount);

    public Task<Result<TValue>> GetAsync(TKey key, Func<Task<Result<TValue>>> load) =>
        entries.GetOrAdd(key, _ => new Lazy<Task<Result<TValue>>>(async () =>
        {
            Interlocked.Increment(ref loadCount);
            return await load();
        })).Value;

    public void Seed(TKey key, TValue value) =>
        entries.TryAdd(key, new Lazy<Task<Result<TValue>>>(() => Task.FromResult(Result.Success(value))));
}

internal static class DiscountSuggestionQuoteDeduplication
{
    internal static (DiscountQuoteAlternative[] Distinct, IReadOnlyDictionary<Guid, Guid> Keys) Deduplicate(
        IReadOnlyList<DiscountQuoteAlternative> alternatives)
    {
        var byLines = new Dictionary<string, Guid>(StringComparer.Ordinal);
        var keys = new Dictionary<Guid, Guid>();
        var distinct = new List<DiscountQuoteAlternative>();
        foreach (DiscountQuoteAlternative alternative in alternatives)
        {
            string signature = JsonSerializer.Serialize(alternative.Lines);
            if (!byLines.TryGetValue(signature, out Guid canonicalKey))
            {
                if (keys.ContainsKey(alternative.Key))
                {
                    throw new InvalidOperationException(
                        $"Discount suggestion quote key '{alternative.Key:D}' maps to conflicting line signatures.");
                }

                canonicalKey = alternative.Key;
                byLines.Add(signature, canonicalKey);
                distinct.Add(alternative);
            }
            else if (keys.TryGetValue(alternative.Key, out Guid existingCanonical)
                && existingCanonical != canonicalKey)
            {
                throw new InvalidOperationException(
                    $"Discount suggestion quote key '{alternative.Key:D}' maps to conflicting line signatures.");
            }

            keys[alternative.Key] = canonicalKey;
        }

        return ([.. distinct], keys);
    }
}

internal static class DiscountSuggestionTargetPolicy
{
    internal static int Resolve(
        bool isExisting,
        int currentQuantity,
        int initialQuantity,
        int suggestedQuantity,
        int packSize,
        int maxOrderQuantity)
    {
        if (isExisting && suggestedQuantity <= currentQuantity)
        {
            return currentQuantity;
        }

        int fallback = isExisting ? currentQuantity : initialQuantity;
        int requested = Math.Max(fallback, suggestedQuantity);
        Result<int> rounded = CartPricing.RoundToPack(requested, packSize);
        int target = rounded.IsSuccess ? rounded.Value : fallback;
        if (maxOrderQuantity > 0 && target > maxOrderQuantity)
        {
            return currentQuantity;
        }

        return target;
    }
}

internal sealed record DiscountSuggestionTargetIdentity(
    Guid VendorProductId,
    int CurrentQuantity,
    int TargetQuantity);

internal static class DiscountSuggestionDeduplicationPolicy
{
    internal static string Key(IEnumerable<DiscountSuggestionTargetIdentity> targets) =>
        string.Join(
            "|",
            targets
                .Where(target => target.TargetQuantity != target.CurrentQuantity)
                .OrderBy(target => target.VendorProductId)
                .ThenBy(target => target.TargetQuantity)
                .Select(target => $"{target.VendorProductId:N}:{target.TargetQuantity}"));
}
