using System.Diagnostics;
using System.Net.Http;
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
    ICustomerStoreAccessApi customers,
    ICustomerDirectoryApi customerDirectory,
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

            IReadOnlyList<Guid> assignedBranches = await customerDirectory.GetStoreVendorBranchIdsAsync(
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
        CandidateTargetPlan[] cartonPlans = SuggestionTargetCalculator.BuildCartonVolumeTargetPlans(
            candidateResult.EffectiveCartonVolumeCandidates,
            candidates,
            request.VendorBranchId,
            request.AllowedProductIds);
        CandidateTargetPlan[] targetPlans = SuggestionTargetCalculator.MergeTargetPlans(previewPlans, cartonPlans);
        ComboTargetPlan[] comboPlans = SuggestionTargetCalculator.BuildComboTargetPlans(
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

    private static string[] ParseCoupons(string? value) =>
        (value ?? string.Empty)
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Distinct(StringComparer.Ordinal)
            .ToArray();

}
