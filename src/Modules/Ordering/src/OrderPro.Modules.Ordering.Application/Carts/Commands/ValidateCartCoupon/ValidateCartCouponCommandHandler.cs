using OrderPro.Modules.Ordering.Domain;
using OrderPro.Modules.Ordering.Domain.Carts;
using OrderPro.Modules.Ordering.Domain.Carts.CartItems;
using OrderPro.Modules.Ordering.Domain.Orders;
using OrderPro.Modules.Ordering.Domain.RoutingOperations;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Ordering.Application.Abstractions.Catalog;
using OrderPro.Modules.Ordering.Application.Abstractions.Customers;
using OrderPro.Modules.Ordering.Application.Abstractions.Data;
using OrderPro.Modules.Ordering.Application.Abstractions.Engagement;
using OrderPro.Modules.Ordering.Application.Abstractions.Idempotency;
using OrderPro.Modules.Ordering.Application.Carts.Queries.GetCart;

namespace OrderPro.Modules.Ordering.Application.Carts.Commands.ValidateCartCoupon;

internal sealed class ValidateCartCouponCommandHandler(
    ICartRepository carts,
    IRoutingOperationRepository operations,
    ICustomerRuleClient customerRules,
    ICatalogRuleClient catalogRules,
    IEngagementDiscountClient discounts,
    IUnitOfWork unitOfWork,
    IDateTimeProvider dateTimeProvider) : ICommandHandler<ValidateCartCouponCommand, CartCouponValidationResponse>
{
    public async Task<Result<CartCouponValidationResponse>> Handle(
        ValidateCartCouponCommand request,
        CancellationToken cancellationToken)
    {
        string code = (request.Code ?? string.Empty).Trim().ToUpperInvariant();
        if (code.Length is 0 or > 64)
        {
            return Result.Failure<CartCouponValidationResponse>(OrderingErrors.CouponCodeInvalid);
        }

        var fingerprint = new { request.CartId, Code = code };
        Result<IdempotencyDecision> evaluated = await CartIdempotency.EvaluateScopedAsync(
            operations,
            request.ActorUserId,
            "validate_cart_coupon",
            request.IdempotencyKey,
            fingerprint,
            cancellationToken);

        if (evaluated.IsFailure)
        {
            return Result.Failure<CartCouponValidationResponse>(evaluated.Error);
        }

        Result<Guid?> replay = CartIdempotency.ReplayOrProceed(evaluated.Value);
        if (replay.IsFailure)
        {
            return Result.Failure<CartCouponValidationResponse>(replay.Error);
        }

        if (replay.Value.HasValue)
        {
            Result<CartResponse> replayCart = await CartResponseFactory.LoadOwnedAsync(
                carts,
                request.ActorUserId,
                request.CartId,
                true,
                cancellationToken);

            if (replayCart.IsFailure)
            {
                return Result.Failure<CartCouponValidationResponse>(replayCart.Error);
            }

            return new CartCouponValidationResponse(
                replayCart.Value.CouponCodes.Contains(code, StringComparer.Ordinal),
                code,
                "replayed",
                0,
                replayCart.Value,
                true);
        }

        Cart? cart = await carts.GetOwnedAsync(request.ActorUserId, request.CartId, cancellationToken);
        if (cart is null)
        {
            return Result.Failure<CartCouponValidationResponse>(CartErrors.NotFound(request.CartId));
        }

        Result version = RowVersionParser.EnsureMatch(cart.RowVersion, request.CartRowVersion);
        if (version.IsFailure)
        {
            return Result.Failure<CartCouponValidationResponse>(version.Error);
        }

        IReadOnlyList<CartItem> items = cart.Items.OrderBy(x => x.Id).ToArray();
        DateTime now = dateTimeProvider.UtcNow;
        Result itemsValid = CartPricing.ValidateItems(items, now);
        if (itemsValid.IsFailure)
        {
            return Result.Failure<CartCouponValidationResponse>(itemsValid.Error);
        }

        string[] current = cart.CouponCodes.Split(',', StringSplitOptions.RemoveEmptyEntries);
        if (!current.Contains(code, StringComparer.Ordinal) && current.Length >= 5)
        {
            return new CartCouponValidationResponse(
                false,
                null,
                "coupon_limit_reached",
                0,
                CartResponseFactory.Create(cart, items, false),
                false);
        }

        Result<CustomerDiscountFacts> audience = await customerRules.GetAsync(
            cart.CustomerId,
            cart.StoreId,
            request.BearerToken,
            cancellationToken);

        if (audience.IsFailure)
        {
            return Result.Failure<CartCouponValidationResponse>(audience.Error);
        }

        Result<CatalogDiscountFacts>[] factResults = await Task.WhenAll(
            items.Select(x => catalogRules.GetAsync(
                x.ProductId,
                cart.CustomerId,
                cart.StoreId,
                request.BearerToken,
                cancellationToken)));

        if (factResults.FirstOrDefault(x => x.IsFailure) is { IsFailure: true } failedFact)
        {
            return Result.Failure<CartCouponValidationResponse>(failedFact.Error);
        }

        var factMap = factResults.Select(x => x.Value).ToDictionary(x => x.ProductId);
        string[] codes = current.Append(code).Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal).ToArray();
        DiscountQuoteLine[] lines = items.Select(x =>
        {
            CatalogDiscountFacts fact = factMap[x.ProductId];
            long unitForQuote = TaxInclusivePricing.NetMinorUnits(x.UnitPriceMinorUnits, fact.TaxPercent);
            return new DiscountQuoteLine(
                x.Id,
                x.ProductId,
                x.VendorId,
                x.Quantity,
                unitForQuote,
                fact.PiecesPerCarton,
                fact.CategoryIds);
        }).ToArray();

        Result<CheckoutDiscountQuote> quote = await discounts.QuoteAsync(
            cart.CustomerId,
            audience.Value.CustomerCategoryIds,
            audience.Value.StoreCategoryIds,
            codes,
            lines,
            request.BearerToken,
            cancellationToken);

        if (quote.IsFailure)
        {
            return Result.Failure<CartCouponValidationResponse>(quote.Error);
        }

        AppliedCheckoutDiscount? applied = quote.Value.Applied.FirstOrDefault(
            x => string.Equals(x.Code, code, StringComparison.OrdinalIgnoreCase));

        if (applied is null)
        {
            return new CartCouponValidationResponse(
                false,
                null,
                "coupon_not_eligible",
                0,
                CartResponseFactory.Create(cart, items, false),
                false);
        }

        Result coupons = cart.SetCoupons(codes, now);
        if (coupons.IsFailure)
        {
            return Result.Failure<CartCouponValidationResponse>(coupons.Error);
        }

        Result claimed = CartIdempotency.Claim(
            operations,
            request.ActorUserId,
            "validate_cart_coupon",
            request.IdempotencyKey,
            fingerprint,
            request.CartId,
            now);

        if (claimed.IsFailure)
        {
            return Result.Failure<CartCouponValidationResponse>(claimed.Error);
        }

        Result saved = await unitOfWork.SaveAsync(
            CartErrors.ConcurrencyConflict,
            CartErrors.Conflict,
            cancellationToken);

        if (saved.IsFailure)
        {
            return Result.Failure<CartCouponValidationResponse>(saved.Error);
        }

        return new CartCouponValidationResponse(
            true,
            code,
            "applied",
            applied.AmountMinorUnits,
            CartResponseFactory.Create(cart, items, false),
            false);
    }
}
