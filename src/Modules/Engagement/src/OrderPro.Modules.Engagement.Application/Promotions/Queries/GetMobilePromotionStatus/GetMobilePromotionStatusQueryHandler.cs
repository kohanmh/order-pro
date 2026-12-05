using System.Data.Common;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Customers.PublicApi;
using OrderPro.Modules.Engagement.Application.Abstractions.Catalog;
using OrderPro.Modules.Engagement.Application.Abstractions.Discounts;
using OrderPro.Modules.Engagement.Application.Discounts.Queries.QuoteDiscounts;
using OrderPro.Modules.Engagement.Application.Discounts.Shared;
using OrderPro.Modules.Engagement.Application.Promotions.Queries.GetMobilePromotions;
using OrderPro.Modules.Engagement.Application.Promotions.Queries.GetPromotions;
using OrderPro.Modules.Engagement.Domain.Discounts;
using OrderPro.Modules.Pricing.PublicApi;

namespace OrderPro.Modules.Engagement.Application.Promotions.Queries.GetMobilePromotionStatus;

internal sealed class GetMobilePromotionStatusQueryHandler(
    IDbConnectionFactory dbConnectionFactory,
    IDateTimeProvider dateTimeProvider,
    ICatalogClient catalogClient,
    ICustomerApi customerApi,
    IPricingApi pricingApi)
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

        CustomerStorefrontAudience storefront = audienceResult.Value;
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
            request.PaymentMethodId,
            request.CouponCodes ?? []);

        if (!DiscountEngine.AudienceMatches(candidate, discountAudience)
            || !candidate.Scheme.HasReservableCapacity(0))
        {
            return Result.Failure<MobilePromotionStatusResponse>(DiscountErrors.StoreNotAllowed);
        }

        HashSet<Guid> offeredProductIds = await LoadOfferedProductIdsAsync(
            request.StoreId,
            candidate,
            cancellationToken);
        HashSet<Guid> assignedVendors = await LoadAssignedVendorsAsync(
            request.StoreId,
            candidate,
            cancellationToken);
        if (!GetMobilePromotionsQueryHandler.IsOfferEligible(candidate, offeredProductIds, assignedVendors))
        {
            return Result.Failure<MobilePromotionStatusResponse>(DiscountErrors.StoreNotAllowed);
        }

        IReadOnlyList<MobilePromotionStatusLineRequest> lines = request.Lines ?? [];
        var linesByProduct = lines
            .Where(line => line.ProductId != Guid.Empty && line.Quantity > 0)
            .GroupBy(line => line.ProductId)
            .ToDictionary(
                group => group.Key,
                group => AggregateLine(group.ToArray()));

        long cartSubtotal = linesByProduct.Values.Sum(line =>
            checked(line.UnitPriceMinorUnits * Math.Max(0, line.Quantity)));
        var cartProductIds = linesByProduct.Keys.ToHashSet();

        List<(Guid? ProductId, string ProductName, LadderProgress? Progress, int PiecesPerCarton, int PackStep)> rawProgress =
            BuildProgress(candidate, linesByProduct, cartSubtotal, cartProductIds);

        Guid[] nameIds =
        [
            .. rawProgress
                .Select(item => item.ProductId)
                .Where(id => id is Guid productId && productId != Guid.Empty)
                .Cast<Guid>()
                .Concat(candidate.ProductIds.Where(offeredProductIds.Contains))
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
                    orderable);
            })
        ];

        bool applied = false;
        long? appliedAmount = null;
        if (linesByProduct.Count > 0)
        {
            QuoteDiscountsInput quote = new(
                storefront.CustomerId,
                storefront.CustomerCategoryIds,
                storefront.StoreCategoryIds,
                request.PaymentMethodId,
                request.CouponCodes ?? [],
                [
                    .. linesByProduct.Values.Select(line => new QuoteDiscountLine(
                        line.ItemId == Guid.Empty ? line.ProductId : line.ItemId,
                        line.ProductId,
                        line.VendorId,
                        line.Quantity,
                        line.UnitPriceMinorUnits,
                        Math.Max(0, line.PiecesPerCarton),
                        line.CategoryIds ?? [],
                        line.VendorBranchId))
                ]);

            Result<DiscountEvaluation> evaluation = await DiscountQuoteEvaluator.EvaluateAsync(
                dbConnectionFactory,
                now,
                quote,
                cancellationToken);
            if (evaluation.IsSuccess)
            {
                AppliedDiscount? match = evaluation.Value.Applied
                    .FirstOrDefault(entry => entry.DiscountId == candidate.Scheme.Id);
                if (match is not null)
                {
                    applied = true;
                    appliedAmount = match.AmountMinorUnits;
                }
            }
        }

        string statusCode = MobilePromotionStatusPolicy.ResolveStatusCode(
            candidate,
            [.. rawProgress.Select(item => (item.ProductId, item.Progress))],
            applied,
            request.PaymentMethodId,
            request.CouponCodes ?? []);

        // Prefer cart appliedDiscounts only when quote confirms — already done above.
        // If quote could not run but client claimed applied, keep Unknown rather than Applied.
        if (!applied && statusCode == MobilePromotionStatusCodes.ConditionsMetNotApplied)
        {
            // keep
        }

        bool multiTier = candidate.Tiers.Count > 1;
        PromotionDiscoveryResponse discovery = PromotionDiscoveryMapper.ToResponse(candidate, now.AddDays(3));

        return new MobilePromotionStatusResponse(
            candidate.Scheme.Id,
            request.CartId,
            request.CartRowVersion,
            statusCode,
            progressItems.Any(item =>
                item.Progress is { ShowProgress: true }
                || item.Progress is { ShowProgress: false, IsActive: true }),
            MobilePromotionStatusPolicy.IsPurchaseConditionMet(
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
                .. candidate.ProductIds
                    .Where(offeredProductIds.Contains)
                    .Select(productId => new MobilePromotionProductResponse(
                        productId,
                        productNames.GetValueOrDefault(productId) ?? string.Empty))
            ],
            [.. candidate.CategoryIds]);
    }

    private static MobilePromotionStatusLineRequest AggregateLine(
        MobilePromotionStatusLineRequest[] lines)
    {
        MobilePromotionStatusLineRequest first = lines[0];
        int quantity = lines.Sum(line => Math.Max(0, line.Quantity));
        int pieces = lines
            .Select(line => line.PiecesPerCarton)
            .Where(value => value > 0)
            .DefaultIfEmpty(0)
            .Min();
        long unit = first.UnitPriceMinorUnits;
        return first with
        {
            Quantity = quantity,
            PiecesPerCarton = pieces,
            UnitPriceMinorUnits = unit,
            CategoryIds = [.. lines.SelectMany(line => line.CategoryIds ?? []).Distinct()]
        };
    }

    private static List<(Guid? ProductId, string ProductName, LadderProgress? Progress, int PiecesPerCarton, int PackStep)> BuildProgress(
        DiscountCandidate candidate,
        Dictionary<Guid, MobilePromotionStatusLineRequest> linesByProduct,
        long cartSubtotal,
        IReadOnlySet<Guid> cartProductIds)
    {
        var items = new List<(Guid? ProductId, string ProductName, LadderProgress? Progress, int PiecesPerCarton, int PackStep)>();
        Discount scheme = candidate.Scheme;

        if (scheme.Category == DiscountCategory.Volume && candidate.ProductIds.Count > 0)
        {
            foreach (Guid productId in candidate.ProductIds.OrderBy(id => id))
            {
                linesByProduct.TryGetValue(productId, out MobilePromotionStatusLineRequest? line);
                int quantity = line?.Quantity ?? 0;
                int pieces = Math.Max(0, line?.PiecesPerCarton ?? 0);
                LadderProgress? progress = DiscountProgressPolicy.Calculate(
                    candidate,
                    quantity,
                    pieces,
                    cartSubtotal,
                    cartProductIds);
                items.Add((productId, string.Empty, progress, pieces, 0));
            }

            return items;
        }

        if (scheme.Category == DiscountCategory.Volume)
        {
            // Open/category volume: progress per cart line that participates.
            if (linesByProduct.Count == 0)
            {
                LadderProgress? empty = DiscountProgressPolicy.Calculate(
                    candidate,
                    0,
                    0,
                    cartSubtotal,
                    cartProductIds);
                items.Add((null, string.Empty, empty, 0, 0));
                return items;
            }

            foreach ((Guid productId, MobilePromotionStatusLineRequest line) in linesByProduct.OrderBy(entry => entry.Key))
            {
                LadderProgress? progress = DiscountProgressPolicy.Calculate(
                    candidate,
                    line.Quantity,
                    Math.Max(0, line.PiecesPerCarton),
                    cartSubtotal,
                    cartProductIds);
                items.Add((productId, string.Empty, progress, Math.Max(0, line.PiecesPerCarton), 0));
            }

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
                progress.ActiveLabel);

    private async Task<HashSet<Guid>> LoadOfferedProductIdsAsync(
        Guid storeId,
        DiscountCandidate candidate,
        CancellationToken cancellationToken)
    {
        Guid[] productIds = [.. candidate.ProductIds.Where(id => id != Guid.Empty)];
        if (productIds.Length == 0)
        {
            return [];
        }

        IReadOnlyList<Guid> branchIds = await customerApi.GetStoreVendorBranchIdsAsync(
            storeId,
            cancellationToken);
        if (branchIds.Count == 0)
        {
            return [];
        }

        IReadOnlyList<Guid> offered = await pricingApi.GetActiveProductIdsForBranchesAsync(
            branchIds,
            productIds,
            cancellationToken);
        return offered.ToHashSet();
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

        IReadOnlyList<Guid> assigned = await customerApi.GetAssignedVendorIdsForStoreAsync(
            storeId,
            cancellationToken);
        return assigned.Where(id => id != Guid.Empty).ToHashSet();
    }
}
