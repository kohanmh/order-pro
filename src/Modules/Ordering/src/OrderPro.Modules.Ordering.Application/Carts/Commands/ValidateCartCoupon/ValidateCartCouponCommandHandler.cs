using OrderPro.BuildingBlocks.Application.Idempotency;
using OrderPro.Modules.Ordering.Domain.Carts;
using OrderPro.Modules.Ordering.Domain.Carts.CartItems;
using OrderPro.Modules.Ordering.Domain.Checkout;
using OrderPro.Modules.Ordering.Application.Abstractions.Catalog;
using OrderPro.Modules.Ordering.Application.Abstractions.Customers;
using OrderPro.Modules.Ordering.Application.Abstractions.Data;
using OrderPro.Modules.Ordering.Application.Abstractions.Engagement;
using OrderPro.Modules.Ordering.Application.Abstractions.Idempotency;
using OrderPro.Modules.Ordering.Application.Carts.Queries.GetCart;
using OrderPro.Modules.Catalog.PublicApi;
using OrderPro.Modules.Customers.PublicApi;
using OrderPro.Modules.Engagement.PublicApi;

namespace OrderPro.Modules.Ordering.Application.Carts.Commands.ValidateCartCoupon;

internal sealed class ValidateCartCouponCommandHandler(
    ICartCommandRepository carts,
    IBusinessIdempotency<OrderingWriteModule> operations,
    ICustomerStoreAccessApi customers,
    ICatalogQueryApi catalog,
    IEngagementPricingApi engagement,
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
        Result<EvaluatedIdempotency> evaluated = await CartIdempotency.EvaluateSharedAsync(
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

        var replay = Result.Success<Guid?>(evaluated.Value.ShouldReplay ? evaluated.Value.ResourceId : null);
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

        CustomerDiscountAudienceLookup audienceLookup = await customers.GetDiscountAudienceAsync(
            request.ActorUserId,
            cart.CustomerId,
            cart.StoreId,
            delegated: false,
            cancellationToken);
        if (!audienceLookup.Succeeded || audienceLookup.Audience is null)
        {
            return Result.Failure<CartCouponValidationResponse>(OrderingErrors.CustomerFactsFailed);
        }

        CustomerDiscountFacts audience = Map(audienceLookup.Audience);
        if (cart.StoreId is not Guid storeId || storeId == Guid.Empty)
        {
            return Result.Failure<CartCouponValidationResponse>(OrderingErrors.CatalogStoreRequired);
        }

        Result<IReadOnlyList<CatalogProductDiscountFacts>> catalogFacts =
            await catalog.GetProductDiscountFactsManyAsync(
                [.. items.Select(item => item.ProductId).Distinct()],
                cart.CustomerId,
                storeId,
                request.ActorUserId,
                cancellationToken);
        if (catalogFacts.IsFailure)
        {
            return Result.Failure<CartCouponValidationResponse>(catalogFacts.Error);
        }

        Result<IReadOnlyDictionary<Guid, CatalogDiscountFacts>> facts = CheckoutPreflightPolicy.IndexComplete(
            items.Select(item => item.ProductId),
            catalogFacts.Value.GroupBy(item => item.ProductId).Select(group => Map(group.First())),
            fact => fact.ProductId);
        if (facts.IsFailure)
        {
            return Result.Failure<CartCouponValidationResponse>(facts.Error);
        }

        string[] codes = current.Append(code).Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal).ToArray();
        DiscountQuoteLine[] lines =
        [
            .. items.Select(item =>
            {
                CatalogDiscountFacts fact = facts.Value[item.ProductId];
                long unitForQuote = TaxInclusivePricing.NetMinorUnits(item.UnitPriceMinorUnits, fact.TaxPercent);
                return new DiscountQuoteLine(
                    item.Id,
                    item.ProductId,
                    item.VendorId,
                    item.Quantity,
                    unitForQuote,
                    fact.PiecesPerCarton,
                    fact.CategoryIds,
                    item.VendorBranchId);
            })
        ];

        Result<CheckoutDiscountQuote> quote = await new InProcessEngagementDiscountClient(engagement)
            .QuoteAsync(
                cart.CustomerId,
                audience.CustomerCategoryIds,
                audience.StoreCategoryIds,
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

        return await OrderingIdempotency.ExecuteResourceAsync(
            operations, evaluated.Value, unitOfWork,
            async (claim, ct) =>
            {
                Result coupons = cart.SetCoupons(codes, now);
                if (coupons.IsFailure)
                {
                    return Result.Failure<CartCouponValidationResponse>(coupons.Error);
                }

                claim(request.CartId);

                Result saved = await unitOfWork.SaveAsync(
                    CartErrors.ConcurrencyConflict,
                    CartErrors.Conflict,
                    ct);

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
            },
            async (replayId, ct) =>
            {
            Result<CartResponse> replayCart = await CartResponseFactory.LoadOwnedAsync(
                carts,
                request.ActorUserId,
                request.CartId,
                true,
                ct);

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
            },
            CartErrors.ConcurrencyConflict, CartErrors.Conflict, cancellationToken);
    }

    private static CustomerDiscountFacts Map(CustomerDiscountAudience audience) =>
        new(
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

    private static CatalogDiscountFacts Map(CatalogProductDiscountFacts facts) =>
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
}
