using System.Diagnostics;
using System.Net.Http;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using OrderPro.BuildingBlocks.Domain;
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
            Result<CartDiscountSuggestionsPageResponse> first =
                await BuildSuggestionsAsync(request, retried: false, cancellationToken);
            return first;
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
        finally
        {
            CartSuggestionTelemetry.End();
        }
    }

    private async Task<Result<CartDiscountSuggestionsPageResponse>> BuildSuggestionsAsync(
        GetCartDiscountSuggestionsQuery request,
        bool retried,
        CancellationToken cancellationToken)
    {
        var stopwatch = Stopwatch.StartNew();
        CartSuggestionTelemetry.Begin();
        if (request.ActorUserId == Guid.Empty || request.CartId == Guid.Empty)
        {
            return Result.Failure<CartDiscountSuggestionsPageResponse>(
                CartErrors.NotFound(request.CartId));
        }

        var cartTimer = Stopwatch.StartNew();
        (CartScope? scope, CurrentCartItem[] currentItems) = await LoadCartAsync(request, cancellationToken);
        CartSuggestionTelemetry.Current?.AddSqlCommand();
        long cartMs = cartTimer.ElapsedMilliseconds;
        if (CartSuggestionTelemetry.Current is { } cartTelemetry)
        {
            cartTelemetry.CartLoadMs = cartMs;
        }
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

        if (request.VendorBranchId is Guid scopedBranch)
        {
            currentItems = [.. currentItems.Where(item => item.VendorBranchId == scopedBranch)];
        }

        if (currentItems.Length == 0)
        {
            return CartDiscountSuggestionsPageResponse.Empty();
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

        Result<CartDiscountSuggestionsPageResponse> selected =
            await SelectSuggestionsAfterInventoryAsync(buildContext, plan!, cancellationToken);
        if (selected.IsFailure)
        {
            return selected;
        }

        (CartScope? latestScope, _) = await LoadCartAsync(request, cancellationToken);
        CartSuggestionTelemetry.Current?.AddSqlCommand();
        if (latestScope is not null
            && !scope.RowVersion.AsSpan().SequenceEqual(latestScope.RowVersion))
        {
            if (!retried)
            {
                if (logger.IsEnabled(LogLevel.Information))
                {
                    logger.LogInformation(
                        "Discount suggestions recalculated after cart row version changed. CartId={CartId}",
                        request.CartId);
                }

                return await BuildSuggestionsAsync(request, retried: true, cancellationToken);
            }

            return CartDiscountSuggestionsPageResponse.Unavailable();
        }

        return selected;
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
            Guid[] assignedBranches = [];
            if (requestedBranch != Guid.Empty)
            {
                Result<IReadOnlyList<CustomerStoreVendorBranch>> mappings =
                    await customers.GetStoreVendorBranchesAsync(scope.StoreId, cancellationToken);
                if (mappings.IsFailure)
                {
                    return Result.Failure<CartDiscountSuggestionsPageResponse>(mappings.Error);
                }

                assignedBranches = [.. mappings.Value.Select(branch => branch.VendorBranchId)];
            }
            Guid[] cartBranches =
            [
                .. currentItems
                    .Where(item => item.VendorBranchId is Guid branch && branch != Guid.Empty)
                    .Select(item => item.VendorBranchId!.Value)
                    .Distinct()
            ];
            Error? branchError = CartSuggestionBranchGuard.Validate(
                requestedBranch,
                assignedBranches,
                cartBranches);
            if (branchError is not null)
            {
                return Result.Failure<CartDiscountSuggestionsPageResponse>(branchError);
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

        var audienceTimer = Stopwatch.StartNew();
        Result<CustomerDiscountFacts> audience = await LoadAudienceAsync(
            request.ActorUserId,
            scope.CustomerId,
            scope.StoreId,
            cancellationToken);
        if (CartSuggestionTelemetry.Current is { } audienceTelemetry)
        {
            audienceTelemetry.AudienceMs = audienceTimer.ElapsedMilliseconds;
        }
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
        if (CartSuggestionTelemetry.Current is { } candidateTelemetry)
        {
            candidateTelemetry.CandidateLoadMs = candidateMs;
        }
        if (candidateResult.IsFailure)
        {
            return (NoSuggestionsForDependencyFailure("discount-candidates", candidateResult.Error), null);
        }

        var existingProductIds = currentItems.Select(item => item.ProductId).ToHashSet();
        Guid[] candidatePool = DiscountSuggestionCandidatePool.Build(
            candidateResult.Value,
            existingProductIds,
            request.AllowedProductIds);
        int newCandidateLimit = candidatePool.Length;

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
        CartDiscountSuggestionBlockedItemResponse[] permissionBlocked =
        [
            .. currentItems
                .Where(item => !permittedIds.Contains(item.ProductId))
                .Select(item => new CartDiscountSuggestionBlockedItemResponse(
                    item.Id,
                    item.ProductId,
                    CartDiscountSuggestionBlockedReasons.ProductNotAllowed))
        ];

        Guid[] permittedPool = [.. candidatePool.Where(permittedIds.Contains)];
        int categoryRejectedCount = candidatePool.Length - permittedPool.Length;

        // Orderability (owner vendor -> store branch -> active offer) is resolved
        // before the candidate cap, full facts, and target pricing.
        var offerTimer = Stopwatch.StartNew();
        Result<(Guid[] ProductIds, IReadOnlyDictionary<Guid, ResolvedProductOffer> Offers)> offerResult =
            await ResolveNewCandidateOffersAsync(
                permittedPool, scope, request.BearerToken, newCandidateLimit,
                request.VendorBranchId, cancellationToken);
        if (CartSuggestionTelemetry.Current is { } offerTelemetry)
        {
            offerTelemetry.BranchOfferLookupMs = offerTimer.ElapsedMilliseconds;
            offerTelemetry.CategoryRejectedCount = categoryRejectedCount;
        }
        if (offerResult.IsFailure)
        {
            return (NoSuggestionsForDependencyFailure("candidate-offers", offerResult.Error), null);
        }

        (Guid[] resolvedProductIds, IReadOnlyDictionary<Guid, ResolvedProductOffer> resolvedOffers) = offerResult.Value;
        HashSet<Guid> relatedSet =
        [
            .. candidateResult.Value.ComboCandidates.SelectMany(combo => combo.Products.Select(product => product.ProductId)),
            .. candidateResult.Value.EffectiveCartonVolumeCandidates
                .Concat(candidateResult.Value.EffectivePieceVolumeCandidates)
                .Concat(candidateResult.Value.EffectiveRialVolumeCandidates)
                .SelectMany(scheme => scheme.ProductIds)
        ];
        Guid[] newProductIds = DiscountSuggestionCandidatePool.CapOrderableIndependent(
            resolvedProductIds,
            relatedSet);
        HashSet<Guid> keptNewProductIds = newProductIds.ToHashSet();
        IReadOnlyDictionary<Guid, ResolvedProductOffer> newOffers = resolvedOffers
            .Where(pair => keptNewProductIds.Contains(pair.Key))
            .ToDictionary(pair => pair.Key, pair => pair.Value);
        int offerRejectedCount = permittedPool.Length - resolvedProductIds.Length;
        Guid[] eligibleExistingIds =
        [
            .. currentItems
                .Where(item => permittedIds.Contains(item.ProductId))
                .Select(item => item.ProductId)
                .Distinct()
        ];
        Guid[] factProductIds = eligibleExistingIds.Concat(newProductIds).Distinct().ToArray();
        if (factProductIds.Length == 0)
        {
            return (permissionBlocked.Length > 0
                ? CartDiscountSuggestionsPageResponse.Blocked(permissionBlocked)
                : Empty(request, "no-permitted-offers", candidateResult.Value.ProductIds.Count,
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
            [.. eligibleExistingIds],
            permissionBlocked));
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
        var blocked = new List<CartDiscountSuggestionBlockedItemResponse>(scoped.BlockedItems);
        var blockedItemIds = blocked.Select(item => item.CartItemId).ToHashSet();
        CurrentCartItem[] permittedItems =
        [
            .. currentItems.Where(item => !blockedItemIds.Contains(item.Id))
        ];
        Guid[] factProductIds =
        [
            .. scoped.ExistingProductIds.Concat(scoped.NewProductIds).Distinct()
        ];

        var factsTimer = Stopwatch.StartNew();
        Result<IReadOnlyDictionary<Guid, CatalogDiscountFacts>> factResult =
            await LoadCatalogFactsAsync(
                factProductIds,
                scope.CustomerId,
                scope.StoreId,
                request.ActorUserId,
                cancellationToken);
        if (CartSuggestionTelemetry.Current is { } factsTelemetry)
        {
            factsTelemetry.CatalogFactsMs = factsTimer.ElapsedMilliseconds;
        }
        if (factResult.IsFailure)
        {
            return (NoSuggestionsForDependencyFailure("catalog-facts", factResult.Error), null);
        }

        InventoryAvailabilityKey[] inventoryKeys =
        [
            .. permittedItems
                .Where(item => item.VendorBranchId is Guid branch && branch != Guid.Empty)
                .Select(item => new InventoryAvailabilityKey(item.ProductId, item.VendorBranchId!.Value))
                .Concat(scoped.NewOffers.Values
                    .Where(offer => offer.Offer is not null)
                    .Select(offer => new InventoryAvailabilityKey(
                        offer.ProductId,
                        offer.Offer!.VendorBranchId)))
                .Distinct()
        ];
        var inventoryTimer = Stopwatch.StartNew();
        InventoryAvailabilityLookup stock = inventoryKeys.Length == 0
            ? InventoryAvailabilityLookup.Empty
            : await LookupInventoryAsync(
                scope.StoreId,
                inventoryKeys,
                cancellationToken);
        long inventoryMs = inventoryTimer.ElapsedMilliseconds;
        if (CartSuggestionTelemetry.Current is { } inventoryTelemetry)
        {
            inventoryTelemetry.InventoryMs = inventoryMs;
        }
        int inventoryBatchCount = CartSuggestionTelemetry.Current?.InventoryBatchCount ?? 0;

        var eligibleItems = new List<CurrentCartItem>();
        foreach (CurrentCartItem item in permittedItems)
        {
            string status = DiscountSuggestionStock.ClassifyCartLine(item, permitted: true, stock);
            if (DiscountSuggestionStock.IsEligible(status))
            {
                eligibleItems.Add(item);
                continue;
            }

            blocked.Add(new CartDiscountSuggestionBlockedItemResponse(item.Id, item.ProductId, status));
        }

        if (eligibleItems.Count > 0)
        {
            Result<IReadOnlyDictionary<Guid, ResolvedProductOffer>> existingOffers =
                await ResolveExistingOffersAsync(
                    [.. eligibleItems.Select(item => item.ProductId).Distinct()],
                    scope,
                    request.BearerToken,
                    request.VendorBranchId,
                    cancellationToken);
            if (existingOffers.IsFailure)
            {
                return (NoSuggestionsForDependencyFailure("existing-offers", existingOffers.Error), null);
            }

            var stillEligible = new List<CurrentCartItem>(eligibleItems.Count);
            foreach (CurrentCartItem item in eligibleItems)
            {
                if (existingOffers.Value.TryGetValue(item.ProductId, out ResolvedProductOffer? resolved)
                    && resolved.Offer is not null
                    && resolved.Offer.VendorBranchId == item.VendorBranchId)
                {
                    stillEligible.Add(item);
                    continue;
                }

                string reason = resolved?.Offer is VerifiedQuote offer
                    && item.VendorBranchId is Guid lineBranch
                    && offer.VendorBranchId != lineBranch
                    ? CartDiscountSuggestionBlockedReasons.InvalidVendorBranch
                    : ClassifyMissingOffer(resolved);
                blocked.Add(new CartDiscountSuggestionBlockedItemResponse(
                    item.Id,
                    item.ProductId,
                    reason));
            }

            eligibleItems = stillEligible;
        }

        CurrentCartItem[] eligible = [.. eligibleItems];
        VerifiedQuoteRequest[] currentQuoteRequests =
        [
            .. eligible.Select(item => new VerifiedQuoteRequest(item.VendorProductId, item.Quantity)).Distinct()
        ];
        var currentQuoteTimer = Stopwatch.StartNew();
        Result<IReadOnlyList<VerifiedQuote>> currentQuoteResult = currentQuoteRequests.Length == 0
            ? Result.Success<IReadOnlyList<VerifiedQuote>>([])
            : await ResolveVerifiedQuotesAsync(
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
        Candidate?[] existingLoaded = await Task.WhenAll(eligible.Select(item =>
            LoadExistingCandidateAsync(
                item,
                scope,
                request.BearerToken,
                factResult.Value,
                currentQuotes.GetValueOrDefault(new VerifiedQuoteRequest(item.VendorProductId, item.Quantity)),
                cancellationToken)));
        long currentFallbackMs = currentFallbackTimer.ElapsedMilliseconds;
        var existingCandidates = new List<Candidate>();
        for (int index = 0; index < eligible.Length; index++)
        {
            if (existingLoaded[index] is Candidate candidate)
            {
                existingCandidates.Add(candidate);
                continue;
            }

            blocked.Add(new CartDiscountSuggestionBlockedItemResponse(
                eligible[index].Id,
                eligible[index].ProductId,
                CartDiscountSuggestionBlockedReasons.InvalidPrice));
        }

        if (request.VendorBranchId is Guid cartBranch
            && currentItems.Any(item => item.VendorBranchId == cartBranch)
            && existingCandidates.All(candidate => candidate.Offer.VendorBranchId != cartBranch)
            && eligible.Length > 0
            && existingCandidates.Count == 0
            && blocked.Count == currentItems.Length)
        {
            // Every line on the requested branch is blocked; suggestions for
            // other lines cannot be computed, but this is not an invalid branch.
        }
        else if (request.VendorBranchId is Guid requiredBranch
            && currentItems.Any(item => item.VendorBranchId == requiredBranch)
            && existingCandidates.Count > 0
            && existingCandidates.All(candidate => candidate.Offer.VendorBranchId != requiredBranch))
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

        Candidate[] candidates = existingCandidates.Concat(newLoaded.OfType<Candidate>()).ToArray();
        if (existingCandidates.Count == 0)
        {
            return (blocked.Count > 0
                ? CartDiscountSuggestionsPageResponse.Complete([], blocked)
                : Empty(request, "no-priced-candidates", scoped.CandidateResult.ProductIds.Count,
                    scoped.CategoryRejectedCount, scoped.OfferRejectedCount), null);
        }

        return (null, new PricedCandidatesBuilt(
            scoped,
            currentQuotes,
            candidates,
            currentQuoteMs,
            currentFallbackMs,
            newCandidateMs,
            stock,
            inventoryBatchCount,
            inventoryMs,
            blocked,
            eligible));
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
        CandidateTargetPlan[] independentPlans = IndependentVolumeSuggestionPlanner.Build(
            candidateResult.EffectiveCartonVolumeCandidates
                .Concat(candidateResult.EffectivePieceVolumeCandidates)
                .Concat(candidateResult.EffectiveRialVolumeCandidates),
            candidates,
            request.VendorBranchId,
            request.AllowedProductIds);
        CandidateTargetPlan[] targetPlans = SuggestionTargetCalculator.MergeTargetPlans(
            previewPlans, independentPlans);
        ComboTargetPlan[] comboPlans =
        [
            .. SuggestionTargetCalculator.BuildComboTargetPlans(
                candidateResult.ComboCandidates,
                candidates,
                request.VendorBranchId,
                request.AllowedProductIds),
            .. IndependentVolumeSuggestionPlanner.BuildCombinations(
                candidateResult.EffectiveCartonVolumeCandidates
                    .Concat(candidateResult.EffectivePieceVolumeCandidates)
                    .Concat(candidateResult.EffectiveRialVolumeCandidates),
                candidates,
                request.VendorBranchId,
                request.AllowedProductIds)
        ];
        InventoryAvailabilityLookup stock = await EnsureStockKeysAsync(
            scope.StoreId,
            priced.Stock,
            [
                .. targetPlans.Select(plan => new InventoryAvailabilityKey(
                    plan.Candidate.Offer.ProductId,
                    plan.Candidate.Offer.VendorBranchId)),
                .. comboPlans.SelectMany(plan => plan.Targets.Select(target =>
                    new InventoryAvailabilityKey(
                        target.Candidate.Offer.ProductId,
                        target.Candidate.Offer.VendorBranchId)))
            ],
            cancellationToken);
        targetPlans = [.. targetPlans.Where(plan => DiscountSuggestionStock.TargetIsReachable(plan, stock))];
        comboPlans =
        [
            .. comboPlans.Where(plan => plan.Targets.All(target =>
                DiscountSuggestionStock.TargetIsReachable(target, stock)))
        ];
        if (targetPlans.Length == 0 && comboPlans.Length == 0)
        {
            return (priced.BlockedItems.Count > 0
                ? CartDiscountSuggestionsPageResponse.Complete([], priced.BlockedItems)
                : EmptyOrBlocked(request, "no-valid-targets", candidateResult.ProductIds.Count,
                    categoryRejectedCount, offerRejectedCount, priced.BlockedItems), null);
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
            return (EmptyOrBlocked(request, "no-preview-benefit", candidateResult.ProductIds.Count,
                categoryRejectedCount, offerRejectedCount, priced.BlockedItems), null);
        }

        Candidate[] currentCandidates = candidates.Where(candidate => candidate.IsExisting).ToArray();
        if (currentCandidates.Length == 0)
        {
            return (EmptyOrBlocked(request, "no-baseline-cart-lines", candidateResult.ProductIds.Count,
                categoryRejectedCount, offerRejectedCount, priced.BlockedItems), null);
        }

        var baselineKey = Guid.NewGuid();
        var baselineAlternative = new DiscountQuoteAlternative(
            baselineKey,
            currentCandidates.Select(candidate => ToQuoteLine(candidate)).ToArray());
        DiscountQuoteAlternative[] proposalAlternatives =
        [
            .. preliminary.Select(item => new DiscountQuoteAlternative(
                item.Key,
                BuildAlternativeLines(currentCandidates, item.Targets)))
        ];
        DiscountQuoteAlternative[] alternatives = [baselineAlternative, .. proposalAlternatives];
        (DiscountQuoteAlternative[] distinctAlternatives, IReadOnlyDictionary<Guid, Guid> quoteKeys) =
            DiscountSuggestionQuoteDeduplication.Deduplicate(alternatives);
        DiscountQuoteAlternative[] distinctProposals =
        [
            .. distinctAlternatives.Where(item => item.Key != baselineKey)
        ];
        if (distinctProposals.Length == 0)
        {
            return (EmptyOrBlocked(request, "no-distinct-proposals", candidateResult.ProductIds.Count,
                categoryRejectedCount, offerRejectedCount, priced.BlockedItems), null);
        }

        DiscountSuggestionQuoteBatching.QuoteBatchPlan batchPlan =
            DiscountSuggestionQuoteBatching.Plan(
                distinctAlternatives.First(item => item.Key == baselineKey),
                distinctProposals,
                alternatives.Length);
        if (CartSuggestionTelemetry.Current is { } quoteTelemetry)
        {
            quoteTelemetry.BaselineQuoteCount = 1;
            quoteTelemetry.ProposedQuoteCount = distinctProposals.Length;
            quoteTelemetry.DuplicateQuoteSkippedCount =
                Math.Max(0, alternatives.Length - distinctAlternatives.Length);
            quoteTelemetry.RawAlternativeCount = alternatives.Length;
            quoteTelemetry.DistinctAlternativeCount = distinctAlternatives.Length;
            quoteTelemetry.DuplicateAlternativeCount =
                Math.Max(0, alternatives.Length - distinctAlternatives.Length);
            quoteTelemetry.AlternativeBatchCount = batchPlan.Batches.Count;
        }

        DateTime evaluationTimeUtc = DateTime.UtcNow;
        var alternativeQuoteTimer = Stopwatch.StartNew();
        DiscountSuggestionQuoteBatching.QuoteBatchExecution quoteExecution =
            await DiscountSuggestionQuoteBatching.ExecuteAsync(
                batchPlan,
                (batch, ct) => QuoteAlternativesAsync(
                    scope.CustomerId,
                    audience.CustomerCategoryIds,
                    audience.StoreCategoryIds,
                    coupons,
                    batch,
                    request.PaymentMethodId,
                    evaluationTimeUtc,
                    ct),
                cancellationToken);
        long alternativeQuoteMs = alternativeQuoteTimer.ElapsedMilliseconds;
        if (CartSuggestionTelemetry.Current is { } batchTelemetry)
        {
            batchTelemetry.SuccessfulBatchCount = quoteExecution.SuccessfulBatchCount;
            batchTelemetry.FailedBatchCount = quoteExecution.FailedBatchCount;
            batchTelemetry.AlternativeBatchSize = quoteExecution.AlternativeBatchSize;
            batchTelemetry.AlternativeQuoteTotalMs = alternativeQuoteMs;
        }

        if (quoteExecution.BaselineInvalid || quoteExecution.BaselineQuote is null)
        {
            logger.LogWarning(
                "Discount suggestions baseline quote failed. Reason={Reason}, FailedBatchCount={FailedBatchCount}",
                quoteExecution.FailureReason,
                quoteExecution.FailedBatchCount);
            return (NoSuggestionsForDependencyFailure(
                "discount-baseline",
                OrderingErrors.DiscountQuoteFailed), null);
        }

        if (quoteExecution.SuccessfulBatchCount == 0)
        {
            return (NoSuggestionsForDependencyFailure(
                "discount-alternatives",
                OrderingErrors.DiscountQuoteFailed), null);
        }

        CheckoutDiscountQuote baselineQuote = quoteExecution.BaselineQuote;
        var quotes = quoteKeys
            .Where(pair => quoteExecution.QuotesByKey.ContainsKey(pair.Value)
                || pair.Value == baselineKey && quoteExecution.QuotesByKey.ContainsKey(baselineKey))
            .ToDictionary(
                pair => pair.Key,
                pair => pair.Value == baselineKey
                    ? baselineQuote
                    : quoteExecution.QuotesByKey[pair.Value]);
        quotes[baselineKey] = baselineQuote;

        CandidateSaving[] quoted = preliminary
            .Where(item => quotes.ContainsKey(item.Key))
            .Select(item => item.WithQuote(
                quotes[item.Key],
                baselineQuote,
                currentCandidates))
            .Where(item => item.IncrementalSavingsMinorUnits > 0 || item.HasNewlyUnlockedGift())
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
            distinctAlternatives.Length,
            stock,
            baselineQuote,
            quoteExecution.PartialFailure,
            0,
            0));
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

        InventoryAvailabilityLookup stock = plan.Stock;
        long stockMs = priced.InventoryMs;
        bool requiresCartResolution = priced.BlockedItems.Count > 0;
        InventoryAvailabilityKey[] giftKeys =
        [
            .. quoted
                .SelectMany(item => item.ProposedQuote is CheckoutDiscountQuote proposed
                    ? DiscountSuggestionGiftStock.CollectKeys(
                        proposed,
                        plan.BaselineQuote,
                        item.Target.Offer.VendorBranchId)
                    : [])
                .Distinct()
        ];
        if (giftKeys.Length > 0)
        {
            var giftTimer = Stopwatch.StartNew();
            stock = await EnsureStockKeysAsync(scope.StoreId, stock, giftKeys, cancellationToken);
            stockMs += giftTimer.ElapsedMilliseconds;
        }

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

            DiscountSuggestionStockOutcome stockCheck =
                DiscountSuggestionStock.Evaluate(item, currentCandidates, stock);
            if (stockCheck == DiscountSuggestionStockOutcome.Available
                && item.ProposedQuote is CheckoutDiscountQuote proposedQuote)
            {
                stockCheck = DiscountSuggestionGiftStock.IsSelectable(
                    proposedQuote,
                    plan.BaselineQuote,
                    item,
                    currentCandidates,
                    stock);
            }

            if (stockCheck == DiscountSuggestionStockOutcome.Available)
            {
                purchasable.Add(item);
            }
            else if (stockCheck == DiscountSuggestionStockOutcome.Insufficient)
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

        var rankingTimer = Stopwatch.StartNew();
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
        long rankingMs = rankingTimer.ElapsedMilliseconds;
        if (CartSuggestionTelemetry.Current is { } rankingTelemetry)
        {
            rankingTelemetry.RankingMs = rankingMs;
            rankingTelemetry.PricePreviewMs = plan.CurrentPreviewMs + plan.TargetPreviewMs;
            rankingTelemetry.FinalSuggestionCount = 0;
        }

        var responseTimer = Stopwatch.StartNew();
        IReadOnlyDictionary<Guid, CatalogProductLookupItem> names = await LoadProductNamesAsync(
            available.Select(item => item.Target.Offer.ProductId).Distinct().ToArray(),
            cancellationToken);
        string cartRowVersion = Convert.ToBase64String(scope.RowVersion);
        CartDiscountSuggestionResponse[] response = available.Select(item =>
        {
            names.TryGetValue(item.Target.Offer.ProductId, out CatalogProductLookupItem? product);
            return new CartDiscountSuggestionResponse(
                DiscountSuggestionIdentity.Create(
                    request.CartId,
                    cartRowVersion,
                    item.Target.Offer.VendorBranchId,
                    item.ReasonDiscountId ?? item.Target.CartonDiscountId,
                    item.SuggestionKind,
                    item.Targets.Select(target => (target.Offer.ProductId, target.TargetQuantity))),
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
                item.AmountsIncludeTax,
                requiresCartResolution,
                item.BaselineQuote?.SubtotalMinorUnits ?? 0,
                item.ProposedQuote?.SubtotalMinorUnits ?? 0,
                item.BaselineQuote?.DiscountMinorUnits ?? 0,
                item.ProposedQuote?.DiscountMinorUnits ?? 0,
                Math.Max(0, (item.ProposedQuote?.DiscountMinorUnits ?? 0) - (item.BaselineQuote?.DiscountMinorUnits ?? 0)),
                item.CurrentPayableMinorUnits,
                item.ProposedPayableMinorUnits,
                item.AdditionalPayableMinorUnits,
                item.CurrentTaxMinorUnits,
                item.ProposedTaxMinorUnits,
                item.AdditionalTaxMinorUnits);
        }).ToArray();
        long responseBuildMs = responseTimer.ElapsedMilliseconds;
        if (CartSuggestionTelemetry.Current is { } responseTelemetry)
        {
            responseTelemetry.ResponseBuildMs = responseBuildMs;
            responseTelemetry.FinalSuggestionCount = response.Length;
            responseTelemetry.CategoryRejectedCount = categoryRejectedCount;
            responseTelemetry.OfferRejectedCount = offerRejectedCount;
            responseTelemetry.InventoryRejectedCount = stockRejectedCount;
        }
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
        if (logger.IsEnabled(LogLevel.Information))
        {
            logger.LogInformation(
                "Discount suggestion telemetry: CartId={CartId}, VendorBranchId={VendorBranchId}, CartLineCount={CartLineCount}, BranchLineCount={BranchLineCount}, EligibleLineCount={EligibleLineCount}, BlockedLineCount={BlockedLineCount}, CandidateCountBeforeFilter={CandidateCountBeforeFilter}, CandidateCountAfterFilter={CandidateCountAfterFilter}, CandidateCountAfterPaging={CandidateCountAfterPaging}, CandidateSchemeCount={CandidateSchemeCount}, CandidateProductCount={CandidateProductCount}, CandidateTargetCount={CandidateTargetCount}, CurrentProductCount={CurrentProductCount}, NewProductCount={NewProductCount}, DistinctInventoryKeyCount={DistinctInventoryKeyCount}, InventoryBatchCount={InventoryBatchCount}, InventoryRequestCount={InventoryRequestCount}, InventoryRejectedCount={InventoryRejectedCount}, InventoryFailedCount={InventoryFailedCount}, CategoryRejectedCount={CategoryRejectedCount}, OfferRejectedCount={OfferRejectedCount}, PricePreviewBatchCount={PricePreviewBatchCount}, PricePreviewTargetCount={PricePreviewTargetCount}, BaselineQuoteCount={BaselineQuoteCount}, ProposedQuoteCount={ProposedQuoteCount}, DuplicateQuoteSkippedCount={DuplicateQuoteSkippedCount}, RawAlternativeCount={RawAlternativeCount}, DistinctAlternativeCount={DistinctAlternativeCount}, DuplicateAlternativeCount={DuplicateAlternativeCount}, AlternativeBatchCount={AlternativeBatchCount}, AlternativeBatchSize={AlternativeBatchSize}, SuccessfulBatchCount={SuccessfulBatchCount}, FailedBatchCount={FailedBatchCount}, RejectedByStock={RejectedByStock}, RejectedByNoBenefit={RejectedByNoBenefit}, NoBenefitRejectedCount={NoBenefitRejectedCount}, ValidSuggestionCount={ValidSuggestionCount}, ReturnedSuggestionCount={ReturnedSuggestionCount}, FinalSuggestionCount={FinalSuggestionCount}, TotalMs={TotalMs}, CartLoadMs={CartLoadMs}, AudienceMs={AudienceMs}, CandidateLoadMs={CandidateLoadMs}, CatalogFactsMs={CatalogFactsMs}, BranchOfferLookupMs={BranchOfferLookupMs}, InventoryMs={InventoryMs}, PricePreviewMs={PricePreviewMs}, AlternativeQuoteTotalMs={AlternativeQuoteTotalMs}, RankingMs={RankingMs}, ResponseBuildMs={ResponseBuildMs}",
                request.CartId,
                request.VendorBranchId,
                currentItems.Length,
                currentItems.Length,
                priced.EligibleItems.Length,
                priced.BlockedItems.Count,
                candidateResult.ProductIds.Count,
                candidates.Length,
                candidates.Length,
                candidateResult.ProductIds.Count,
                candidates.Length,
                targets.Length,
                scoped.ExistingProductIds.Count,
                scoped.NewProductIds.Length,
                stock.Quantities.Count + stock.FailedKeys.Count,
                CartSuggestionTelemetry.Current?.InventoryBatchCount ?? 0,
                CartSuggestionTelemetry.Current?.InventoryRequestCount ?? 0,
                stockRejectedCount,
                stockLookupFailedCount,
                categoryRejectedCount,
                offerRejectedCount,
                CartSuggestionTelemetry.Current?.PricePreviewBatchCount ?? 0,
                targets.Length,
                CartSuggestionTelemetry.Current?.BaselineQuoteCount ?? 1,
                CartSuggestionTelemetry.Current?.ProposedQuoteCount ?? plan.DistinctAlternativeCount,
                CartSuggestionTelemetry.Current?.DuplicateQuoteSkippedCount
                    ?? Math.Max(0, preliminary.Length + 1 - plan.DistinctAlternativeCount),
                CartSuggestionTelemetry.Current?.RawAlternativeCount ?? 0,
                CartSuggestionTelemetry.Current?.DistinctAlternativeCount ?? plan.DistinctAlternativeCount,
                CartSuggestionTelemetry.Current?.DuplicateAlternativeCount ?? 0,
                CartSuggestionTelemetry.Current?.AlternativeBatchCount ?? 0,
                CartSuggestionTelemetry.Current?.AlternativeBatchSize ?? 0,
                CartSuggestionTelemetry.Current?.SuccessfulBatchCount ?? 0,
                CartSuggestionTelemetry.Current?.FailedBatchCount ?? 0,
                stockRejectedCount,
                Math.Max(0, preliminary.Length - quoted.Length),
                Math.Max(0, preliminary.Length - quoted.Length),
                confirmed.Length,
                response.Length,
                response.Length,
                stopwatch.ElapsedMilliseconds,
                CartSuggestionTelemetry.Current?.CartLoadMs ?? cartMs,
                CartSuggestionTelemetry.Current?.AudienceMs ?? 0,
                CartSuggestionTelemetry.Current?.CandidateLoadMs ?? scoped.CandidateMs,
                CartSuggestionTelemetry.Current?.CatalogFactsMs ?? 0,
                CartSuggestionTelemetry.Current?.BranchOfferLookupMs ?? 0,
                CartSuggestionTelemetry.Current?.InventoryMs ?? priced.InventoryMs,
                CartSuggestionTelemetry.Current?.PricePreviewMs ?? plan.CurrentPreviewMs + plan.TargetPreviewMs,
                CartSuggestionTelemetry.Current?.AlternativeQuoteTotalMs ?? plan.AlternativeQuoteMs,
                rankingMs,
                responseBuildMs);
            logger.LogInformation(
                "Discount suggestion catalog facts: CartId={CartId}, CatalogFactsInputCount={CatalogFactsInputCount}, CatalogFactsDistinctCount={CatalogFactsDistinctCount}, CatalogFactsBatchCount={CatalogFactsBatchCount}, CatalogFactsMaxBatchSize={CatalogFactsMaxBatchSize}, CatalogFactsReturnedCount={CatalogFactsReturnedCount}, CatalogFactsMissingCount={CatalogFactsMissingCount}, CandidatePageCount={CandidatePageCount}, CandidateCount={CandidateCount}, FailedStage={FailedStage}, DependencyErrorCode={DependencyErrorCode}, ResultStatus={ResultStatus}",
                request.CartId,
                CartSuggestionTelemetry.Current?.CatalogFactsInputCount ?? 0,
                CartSuggestionTelemetry.Current?.CatalogFactsDistinctCount ?? 0,
                CartSuggestionTelemetry.Current?.CatalogFactsBatchCount ?? 0,
                CartSuggestionTelemetry.Current?.CatalogFactsMaxBatchSize ?? 0,
                CartSuggestionTelemetry.Current?.CatalogFactsReturnedCount ?? 0,
                CartSuggestionTelemetry.Current?.CatalogFactsMissingCount ?? 0,
                CartSuggestionTelemetry.Current?.CandidatePageCount ?? 0,
                CartSuggestionTelemetry.Current?.CandidateCount ?? candidateResult.ProductIds.Count,
                CartSuggestionTelemetry.Current?.FailedStage,
                CartSuggestionTelemetry.Current?.DependencyErrorCode,
                CartSuggestionTelemetry.Current?.ResultStatus);
        }

        if (plan.PartialQuoteFailure)
        {
            return new CartDiscountSuggestionsPageResponse(
                CartDiscountSuggestionsPageResponse.StatusPartial,
                response,
                priced.BlockedItems);
        }

        if (response.Length == 0 && priced.BlockedItems.Count == 0)
        {
            return CartDiscountSuggestionsPageResponse.Empty();
        }

        return CartDiscountSuggestionsPageResponse.Complete(response, priced.BlockedItems);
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
        return CartDiscountSuggestionsPageResponse.Complete(suggestions, blockedItems, failed);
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
            return await BuildSuggestionsAsync(request, retried: false, cancellationToken);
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
        return CartDiscountSuggestionsPageResponse.Empty();
    }

    private CartDiscountSuggestionsPageResponse EmptyOrBlocked(
        GetCartDiscountSuggestionsQuery request,
        string stage,
        int candidateCount,
        int categoryRejected,
        int offerRejected,
        IReadOnlyList<CartDiscountSuggestionBlockedItemResponse> blockedItems) =>
        blockedItems.Count > 0
            ? CartDiscountSuggestionsPageResponse.Complete([], blockedItems)
            : Empty(request, stage, candidateCount, categoryRejected, offerRejected);

    private Result<CartDiscountSuggestionsPageResponse> NoSuggestionsForDependencyFailure(
        string stage,
        Error error)
    {
        logger.LogWarning(
            "Discount suggestions returned no results because stage {Stage} failed. Error: {ErrorCode}",
            stage,
            error.Code);
        if (CartSuggestionTelemetry.Current is { } telemetry)
        {
            telemetry.FailedStage = stage;
            telemetry.DependencyErrorCode = error.Code;
            telemetry.ResultStatus = CartDiscountSuggestionsPageResponse.StatusUnavailable;
        }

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

    internal async Task<Result<IReadOnlyDictionary<Guid, CatalogDiscountFacts>>> LoadCatalogFactsAsync(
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

        Result<DiscountSuggestionCatalogFactsBatching.LoadOutcome> loaded =
            await DiscountSuggestionCatalogFactsBatching.LoadAsync(
                catalog,
                productIds,
                customerId,
                storeId,
                actorUserId,
                MapCatalogFacts,
                batch =>
                {
                    if (logger.IsEnabled(LogLevel.Debug))
                    {
                        logger.LogDebug(
                            "Catalog facts batch: BatchNumber={BatchNumber}, BatchSize={BatchSize}, DurationMs={DurationMs}, ReturnedCount={ReturnedCount}, Result={Result}, ErrorCode={ErrorCode}",
                            batch.BatchNumber,
                            batch.BatchSize,
                            batch.DurationMs,
                            batch.ReturnedCount,
                            batch.Result,
                            batch.ErrorCode);
                    }
                },
                cancellationToken);
        if (CartSuggestionTelemetry.Current is { } factsTelemetry)
        {
            factsTelemetry.CatalogFactsInputCount = productIds.Count;
            factsTelemetry.CatalogFactsDistinctCount = DiscountSuggestionCatalogFactsBatching.Normalize(productIds).Length;
            if (loaded.IsSuccess)
            {
                factsTelemetry.CatalogFactsBatchCount = loaded.Value.BatchCount;
                factsTelemetry.CatalogFactsMaxBatchSize = loaded.Value.MaxBatchSize;
                factsTelemetry.CatalogFactsReturnedCount = loaded.Value.ReturnedCount;
                factsTelemetry.CatalogFactsMissingCount = loaded.Value.MissingCount;
            }
        }

        return loaded.IsFailure
            ? Result.Failure<IReadOnlyDictionary<Guid, CatalogDiscountFacts>>(loaded.Error)
            : Result.Success(loaded.Value.Facts);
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

    private async Task<Result<IReadOnlyDictionary<Guid, ResolvedProductOffer>>> ResolveExistingOffersAsync(
        Guid[] productIds,
        CartScope scope,
        string bearer,
        Guid? vendorBranchId,
        CancellationToken cancellationToken)
    {
        var offers = new Dictionary<Guid, ResolvedProductOffer>();
        foreach (Guid[] chunk in productIds.Chunk(100))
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
                return Result.Failure<IReadOnlyDictionary<Guid, ResolvedProductOffer>>(resolved.Error);
            }

            foreach (PricingResolvedProductOffer item in resolved.Value)
            {
                ResolvedProductOffer mapped = Map(item);
                if (mapped.Offer is not null
                    && vendorBranchId is Guid branch
                    && mapped.Offer.VendorBranchId != branch)
                {
                    offers[mapped.ProductId] = mapped with { Offer = null, SkipReason = "no_store_vendor_branch" };
                    continue;
                }

                offers[mapped.ProductId] = mapped;
            }
        }

        return offers;
    }

    private static string ClassifyMissingOffer(ResolvedProductOffer? resolved) =>
        resolved?.SkipReason switch
        {
            "no_store_vendor_branch" or "no_orderable_branches" or "product_owner_missing" =>
                CartDiscountSuggestionBlockedReasons.InvalidVendorBranch,
            "product_inactive" or "no_vendor_product" or "offer_unavailable" =>
                CartDiscountSuggestionBlockedReasons.InactiveOffer,
            _ => CartDiscountSuggestionBlockedReasons.InactiveOffer
        };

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
        const int candidatePageSize = 100;
        const int maxCandidatePages = 20;
        EngagementAmazingCandidatesResult firstPage = await engagement.GetAmazingProductCandidatesAsync(
            customerId,
            customerCategories,
            storeCategories,
            coupons,
            storeId,
            vendorBranchId,
            page: 1,
            pageSize: candidatePageSize,
            cancellationToken);
        if (!firstPage.Succeeded)
        {
            return Result.Failure<DiscountProductCandidates>(OrderingErrors.DiscountQuoteFailed);
        }

        var mergedProductIds = new List<Guid>();
        var seenProductIds = new HashSet<Guid>();
        int pageCount = 1;
        IReadOnlyList<Guid> currentPageIds = firstPage.ProductIds;
        void AppendPage(IReadOnlyList<Guid> productIds)
        {
            foreach (Guid productId in productIds)
            {
                if (productId != Guid.Empty && seenProductIds.Add(productId))
                {
                    mergedProductIds.Add(productId);
                }
            }
        }

        AppendPage(currentPageIds);
        while (currentPageIds.Count >= candidatePageSize && pageCount < maxCandidatePages)
        {
            cancellationToken.ThrowIfCancellationRequested();
            int nextPage = pageCount + 1;
            EngagementAmazingCandidatesResult next = await engagement.GetAmazingProductCandidatesAsync(
                customerId,
                customerCategories,
                storeCategories,
                coupons,
                storeId,
                vendorBranchId,
                page: nextPage,
                pageSize: candidatePageSize,
                cancellationToken);
            if (!next.Succeeded)
            {
                return Result.Failure<DiscountProductCandidates>(OrderingErrors.DiscountQuoteFailed);
            }

            int before = mergedProductIds.Count;
            currentPageIds = next.ProductIds;
            AppendPage(currentPageIds);
            pageCount = nextPage;
            if (mergedProductIds.Count == before)
            {
                break;
            }
        }

        if (CartSuggestionTelemetry.Current is { } candidateTelemetry)
        {
            candidateTelemetry.CandidatePageCount = pageCount;
            candidateTelemetry.CandidateCount = mergedProductIds.Count;
        }

        EngagementAmazingCandidatesResult loaded = firstPage with { ProductIds = mergedProductIds };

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
                            tier.Value,
                            tier.ProductIds,
                            tier.CalculationBasis,
                            tier.TierOrder,
                            tier.RewardKind,
                            tier.TierId,
                            tier.MinDistinctProducts,
                            tier.MaxDistinctProducts,
                            tier.MinCartons,
                            tier.MaxCartons,
                            tier.MaxAmount,
                            tier.RewardScope,
                            tier.Products is null
                                ? null
                                : [.. tier.Products.Select(product => new DiscountCartonVolumeTierProduct(
                                    product.ProductId,
                                    product.MinQuantity,
                                    product.MaxQuantity,
                                    product.IsRequired))]))
                    ],
                    candidate.IsPercentReward))
            ],
            [
                .. (loaded.PieceVolumeCandidates ?? []).Select(candidate => new DiscountCartonVolumeCandidate(
                    candidate.DiscountId,
                    candidate.Name,
                    candidate.ProductIds,
                    [
                        .. candidate.Tiers.Select(tier => new DiscountCartonVolumeTier(
                            tier.MinQuantity,
                            tier.MaxQuantity,
                            tier.MinAmount,
                            tier.Value,
                            tier.ProductIds,
                            tier.CalculationBasis,
                            tier.TierOrder,
                            tier.RewardKind,
                            tier.TierId,
                            tier.MinDistinctProducts,
                            tier.MaxDistinctProducts,
                            tier.MinCartons,
                            tier.MaxCartons,
                            tier.MaxAmount,
                            tier.RewardScope,
                            tier.Products is null
                                ? null
                                : [.. tier.Products.Select(product => new DiscountCartonVolumeTierProduct(
                                    product.ProductId,
                                    product.MinQuantity,
                                    product.MaxQuantity,
                                    product.IsRequired))]))
                    ],
                    candidate.IsPercentReward))
            ],
            [
                .. (loaded.RialVolumeCandidates ?? []).Select(candidate => new DiscountCartonVolumeCandidate(
                    candidate.DiscountId,
                    candidate.Name,
                    candidate.ProductIds,
                    [
                        .. candidate.Tiers.Select(tier => new DiscountCartonVolumeTier(
                            tier.MinQuantity,
                            tier.MaxQuantity,
                            tier.MinAmount,
                            tier.Value,
                            tier.ProductIds,
                            tier.CalculationBasis,
                            tier.TierOrder,
                            tier.RewardKind,
                            tier.TierId,
                            tier.MinDistinctProducts,
                            tier.MaxDistinctProducts,
                            tier.MinCartons,
                            tier.MaxCartons,
                            tier.MaxAmount,
                            tier.RewardScope,
                            tier.Products is null
                                ? null
                                : [.. tier.Products.Select(product => new DiscountCartonVolumeTierProduct(
                                    product.ProductId,
                                    product.MinQuantity,
                                    product.MaxQuantity,
                                    product.IsRequired))]))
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
                CartSuggestionTelemetry.Current?.AddPricePreviewCall();
                CartSuggestionTelemetry.Current?.AddPricePreviewBatch();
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
        DateTime evaluationTimeUtc,
        CancellationToken cancellationToken)
    {
        if (alternatives.Count == 0)
        {
            return Result.Success<IReadOnlyList<DiscountQuoteAlternativeResult>>([]);
        }

        if (alternatives.Count > DiscountQuoteLimits.MaxAlternatives)
        {
            logger.LogWarning(
                "Discount suggestion quote batch exceeded contract. AlternativeCount={AlternativeCount}, Reason={Reason}",
                alternatives.Count,
                "TooManyAlternatives");
            return Result.Failure<IReadOnlyList<DiscountQuoteAlternativeResult>>(
                OrderingErrors.DiscountQuoteFailed);
        }

        EngagementQuoteAlternativesResult quoted = await engagement.QuoteCartAlternativesAtAsync(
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
            evaluationTimeUtc,
            paymentMethodId,
            cancellationToken);
        if (!quoted.Succeeded)
        {
            logger.LogWarning(
                "Discount suggestion quote batch failed. ErrorCode={ErrorCode}, FailureReason={FailureReason}, AlternativeCount={AlternativeCount}",
                quoted.ErrorCode,
                quoted.FailureReason,
                alternatives.Count);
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
            ])
        {
            VolumeRewards =
            [
                .. quote.VolumeRewards.Select(reward => new CheckoutVolumeReward(
                    reward.DiscountId,
                    reward.VendorId,
                    reward.TierId,
                    reward.Basis,
                    reward.RewardKind,
                    reward.Percent,
                    reward.FixedAmountMinorUnits,
                    [
                        .. reward.GiftOptions.Select(option => new CheckoutVolumeGiftOption(
                            option.OptionId,
                            [
                                .. option.Items.Select(item =>
                                    new CheckoutVolumeGiftItem(item.ProductId, item.Quantity, item.Unit))
                            ]))
                    ],
                    reward.Name,
                    reward.TierMinimum,
                    reward.TierOrder,
                    reward.MinDistinctProducts,
                    reward.MaxDistinctProducts,
                    reward.ActualDistinctProducts))
            ]
        };

    private async Task<InventoryAvailabilityLookup> EnsureStockKeysAsync(
        Guid storeId,
        InventoryAvailabilityLookup current,
        InventoryAvailabilityKey[] keys,
        CancellationToken cancellationToken)
    {
        InventoryAvailabilityKey[] missing =
        [
            .. keys
                .Where(key => key.ProductId != Guid.Empty && key.VendorBranchId != Guid.Empty)
                .Distinct()
                .Where(key => !current.Quantities.ContainsKey(key) && !current.FailedKeys.Contains(key))
        ];
        if (missing.Length == 0)
        {
            return current;
        }

        InventoryAvailabilityLookup extra = await LookupInventoryAsync(
            storeId,
            missing,
            cancellationToken);
        var quantities = new Dictionary<InventoryAvailabilityKey, decimal>(current.Quantities);
        foreach ((InventoryAvailabilityKey key, decimal quantity) in extra.Quantities)
        {
            quantities[key] = quantity;
        }

        var failed = new HashSet<InventoryAvailabilityKey>(current.FailedKeys);
        foreach (InventoryAvailabilityKey key in extra.FailedKeys)
        {
            failed.Add(key);
        }

        return new InventoryAvailabilityLookup(quantities, failed)
        {
            BatchCount = current.BatchCount + extra.BatchCount
        };
    }

    private async Task<InventoryAvailabilityLookup> LookupInventoryAsync(
        Guid storeId,
        InventoryAvailabilityKey[] keys,
        CancellationToken cancellationToken)
    {
        CartSuggestionTelemetry.Current?.AddInventoryLookup(keys.Length);
        InventoryAvailabilityLookup lookup =
            await inventory.LookupAvailableQuantitiesAsync(storeId, keys, cancellationToken);
        for (int index = 0; index < lookup.BatchCount; index++)
        {
            CartSuggestionTelemetry.Current?.AddInventoryBatch();
        }

        if (lookup.FailedKeys.Count > 0)
        {
            CartSuggestionTelemetry.Current?.AddInventoryFailed(lookup.FailedKeys.Count);
        }

        return lookup;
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
                    plan.TierFixedAmountMinorUnits,
                    plan.TierId,
                    plan.CalculationBasis,
                    plan.RewardKind,
                    plan.MinDistinctProducts,
                    plan.MaxDistinctProducts);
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
