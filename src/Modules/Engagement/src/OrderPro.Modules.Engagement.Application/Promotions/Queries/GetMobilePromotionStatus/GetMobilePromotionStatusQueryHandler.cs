using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Catalog.PublicApi;
using OrderPro.Modules.Customers.PublicApi;
using OrderPro.Modules.Engagement.Application.Promotions.Queries.GetMobilePromotions;
using OrderPro.Modules.Engagement.Domain.Discounts;
using OrderPro.Modules.Ordering.PublicApi;

namespace OrderPro.Modules.Engagement.Application.Promotions.Queries.GetMobilePromotionStatus;

internal sealed class GetMobilePromotionStatusQueryHandler(
    ICustomerStoreAccessApi customerApi,
    IOrderingPromotionCartApi orderingCartApi,
    IPromotionStatusEvaluator evaluator)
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

        IReadOnlyList<(Guid PromotionId, Result<MobilePromotionStatusResponse> Result)> evaluated =
            await evaluator.EvaluateManyAsync(
                request.UserId,
                request.CustomerId,
                request.StoreId,
                [request.PromotionId],
                storefront,
                cart,
                cancellationToken);
        return evaluated.Count == 0
            ? Result.Failure<MobilePromotionStatusResponse>(DiscountErrors.NotFound(request.PromotionId))
            : evaluated[0].Result;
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
        _ = productFacts;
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
        if (scheme.Category == DiscountCategory.Volume)
        {
            DiscountLine[] lines =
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
            ];
            LadderProgress? progress = VolumeIndependentProgressPolicy.Summarize(candidate, lines);
            items.Add((null, string.Empty, progress, 0, 0));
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

}
