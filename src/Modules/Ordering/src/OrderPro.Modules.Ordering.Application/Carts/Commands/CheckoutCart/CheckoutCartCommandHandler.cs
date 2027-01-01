using OrderPro.BuildingBlocks.Application.Idempotency;
using OrderPro.Modules.Ordering.Domain.Carts;
using OrderPro.Modules.Ordering.Domain.Carts.CartItems;
using OrderPro.Modules.Ordering.Domain.Carts.CartVolumeGiftChoices;
using OrderPro.Modules.Ordering.Domain.Checkout;
using OrderPro.Modules.Ordering.Domain.DeliveryMethods;
using OrderPro.Modules.Ordering.Domain.Orders;
using OrderPro.Modules.Ordering.Domain.Orders.OrderLines;
using OrderPro.Modules.Ordering.Domain.Orders.OrderVolumeGiftDecisions;
using OrderPro.Modules.Ordering.Domain.PaymentMethods;
using OrderPro.Modules.Ordering.Domain.VendorOrders;
using OrderPro.Modules.Ordering.Application.Abstractions.Catalog;
using OrderPro.Modules.Ordering.Application.Abstractions.Customers;
using OrderPro.Modules.Ordering.Application.Abstractions.Data;
using OrderPro.Modules.Ordering.Application.Abstractions.Engagement;
using OrderPro.Modules.Ordering.Application.Abstractions.Idempotency;
using OrderPro.Modules.Ordering.Application.Abstractions.Inventory;
using OrderPro.Modules.Ordering.Application.Abstractions.Pricing;
using OrderPro.Modules.Ordering.Application.Carts;
using OrderPro.Modules.Catalog.PublicApi;
using OrderPro.Modules.Customers.PublicApi;
using OrderPro.Modules.Engagement.PublicApi;
using OrderPro.Modules.Inventory.PublicApi;
using OrderPro.Modules.Pricing.PublicApi;
using System.Diagnostics;
using Microsoft.Extensions.Logging;

namespace OrderPro.Modules.Ordering.Application.Carts.Commands.CheckoutCart;

internal sealed class CheckoutCartCommandHandler(
    ICartCommandRepository carts,
    IOrderCommandRepository orders,
    IVendorOrderCommandRepository vendorOrders,
    IBusinessIdempotency<OrderingWriteModule> operations,
    IPaymentMethodCommandRepository payments,
    IDeliveryMethodCommandRepository deliveries,
    ICustomerStoreAccessApi customers,
    ICustomerCheckoutApi checkoutCustomers,
    ICatalogQueryApi catalog,
    IPricingQueryApi pricing,
    IInventoryAvailabilityApi inventory,
    IEngagementReservationApi engagement,
    IUnitOfWork unitOfWork,
    IDateTimeProvider dateTimeProvider,
    ILogger<CheckoutCartCommandHandler> logger,
    IOrderStockReservationCoordinator stockReservation) : ICommandHandler<CheckoutCartCommand, CheckoutResponse>
{
    public async Task<Result<CheckoutResponse>> Handle(
        CheckoutCartCommand request,
        CancellationToken cancellationToken)
    {
        var checkoutWatch = Stopwatch.StartNew();
        string notes = (request.Notes ?? string.Empty).Trim();

        var fingerprint = new
        {
            request.CartId,
            request.PaymentMethodId,
            request.DeliveryMethodId,
            request.VendorId,
            request.VendorBranchId,
            Notes = notes
        };

        Result<EvaluatedIdempotency> evaluated = await CartIdempotency.EvaluateSharedAsync(
            operations,
            request.ActorUserId,
            "checkout_cart",
            request.IdempotencyKey,
            fingerprint,
            cancellationToken);

        if (evaluated.IsFailure)
        {
            return Result.Failure<CheckoutResponse>(evaluated.Error);
        }

        var replay = Result.Success<Guid?>(evaluated.Value.ShouldReplay ? evaluated.Value.ResourceId : null);
        if (replay.IsFailure)
        {
            return Result.Failure<CheckoutResponse>(replay.Error);
        }

        if (replay.Value.HasValue)
        {
            Order? existingOrder = await orders.GetByIdAsync(replay.Value.Value, cancellationToken);
            if (existingOrder is null)
            {
                return Result.Failure<CheckoutResponse>(OrderErrors.NotFound(replay.Value.Value));
            }
            if (existingOrder.DiscountReservationId is Guid reservationId)
            {
                try
                {
                    bool committed = await engagement.IsReservationCommittedAsync(
                        reservationId,
                        existingOrder.Id,
                        cancellationToken);
                    if (!committed)
                    {
                        return CheckoutResponse.PendingDiscountCommit(existingOrder.Id);
                    }
                }
                catch (Exception exception) when (exception is not OperationCanceledException || exception is TaskCanceledException)
                {
                    logger.LogWarning(exception, "Could not verify discount reservation for order {OrderId}", existingOrder.Id);
                    return CheckoutResponse.PendingDiscountCommit(existingOrder.Id);
                }
            }

            return CheckoutResponse.Submitted(replay.Value.Value);
        }

        var cartWatch = Stopwatch.StartNew();
        Cart? previewCart = await carts.GetOwnedAsync(request.ActorUserId, request.CartId, cancellationToken);
        cartWatch.Stop();
        if (previewCart is null)
        {
            return Result.Failure<CheckoutResponse>(CartErrors.NotFound(request.CartId));
        }

        Result version = RowVersionParser.EnsureMatch(previewCart.RowVersion, request.CartRowVersion);
        if (version.IsFailure)
        {
            return Result.Failure<CheckoutResponse>(version.Error);
        }

        Result<IReadOnlyList<CartItem>> scoped = CheckoutWorkflow.SelectItems(
            previewCart.Items,
            request.VendorId,
            request.VendorBranchId);
        if (scoped.IsFailure)
        {
            return Result.Failure<CheckoutResponse>(scoped.Error);
        }

        Result branchesActive = await CheckoutWorkflow.EnsureVendorBranchesActiveAsync(
            scoped.Value,
            pricing,
            cancellationToken);
        if (branchesActive.IsFailure)
        {
            return Result.Failure<CheckoutResponse>(branchesActive.Error);
        }

        DateTime now = dateTimeProvider.UtcNow;
        var prepareWatch = Stopwatch.StartNew();
        Result<CheckoutContext> context = await CheckoutWorkflow.PrepareAsync(
            previewCart,
            scoped.Value,
            customers,
            request.ActorUserId,
            catalog,
            pricing,
            request.BearerToken,
            now,
            cancellationToken,
            request.PricingUserId,
            request.IsVisitorSession);
        prepareWatch.Stop();

        if (context.IsFailure)
        {
            return Result.Failure<CheckoutResponse>(context.Error);
        }

        IReadOnlyList<PaymentMethod> paymentMethods = await payments.ListAsync(cancellationToken);

        IReadOnlyList<DeliveryMethod> deliveryMethods = await deliveries.ListAsync(cancellationToken);

        Result<Guid> payment = CheckoutMethodResolver.ResolvePayment(paymentMethods, request.PaymentMethodId);

        if (payment.IsFailure)
        {
            return Result.Failure<CheckoutResponse>(payment.Error);
        }

        Result<Guid> delivery = CheckoutMethodResolver.ResolveDelivery(deliveryMethods, request.DeliveryMethodId);
        if (delivery.IsFailure)
        {
            return Result.Failure<CheckoutResponse>(delivery.Error);
        }

        Result productMethods = CartPricing.ValidateMethodRestrictions(
            context.Value.Facts.Values,
            payment.Value,
            delivery.Value);

        if (productMethods.IsFailure)
        {
            return Result.Failure<CheckoutResponse>(productMethods.Error);
        }

        Result audienceMethods = CartPricing.ValidateAudienceMethodRestrictions(
            context.Value.Audience,
            payment.Value,
            delivery.Value);

        if (audienceMethods.IsFailure)
        {
            return Result.Failure<CheckoutResponse>(audienceMethods.Error);
        }

        Result vendorMethods = CartPricing.ValidateVendorMethodRestrictions(
            context.Value.LiveQuotes,
            payment.Value,
            delivery.Value);

        if (vendorMethods.IsFailure)
        {
            return Result.Failure<CheckoutResponse>(vendorMethods.Error);
        }

        Result<Order> created = Order.Create(
            request.OrderUserId,
            previewCart.CustomerId,
            now,
            previewCart.StoreId,
            request.OrderUserId,
            request.VisitId,
            CheckoutOrderIdentity.FromCheckoutKey(request.ActorUserId, request.CartId, request.IdempotencyKey));

        if (created.IsFailure)
        {
            return Result.Failure<CheckoutResponse>(created.Error);
        }

        Order order = created.Value;
        string[] coupons = previewCart.CouponCodes.Split(
            ',',
            StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        var reserveWatch = Stopwatch.StartNew();
        EngagementDiscountReservationResult reserved = await engagement.ReserveDiscountsAsync(
            order.Id,
            previewCart.CustomerId,
            context.Value.Audience.CustomerCategoryIds,
            context.Value.Audience.StoreCategoryIds,
            payment.Value,
            coupons,
            [.. context.Value.QuoteLines.Select(ToEngagementLine)],
            cancellationToken);
        reserveWatch.Stop();

        if (!reserved.Succeeded || reserved.Quote is null)
        {
            logger.LogWarning(
                "Discount reservation failed: CartId={CartId}, OrderId={OrderId}, FailureCode={FailureCode}, FailureStage={FailureStage}, ReserveMs={ReserveMs}",
                request.CartId,
                order.Id,
                reserved.ErrorCode,
                "reserve",
                reserveWatch.ElapsedMilliseconds);
            return Result.Failure<CheckoutResponse>(EngagementDiscountReservationErrors.Map(reserved.ErrorCode));
        }

        CheckoutDiscountReservation reservation = ToCheckoutReservation(reserved);

        var persistWatch = Stopwatch.StartNew();
        Result<CheckoutResponse> persisted;
        try
        {
            persisted = Result.Failure<CheckoutResponse>(CartErrors.ConcurrencyConflict);
            for (int attempt = 1; attempt <= 3; attempt++)
            {
                if (attempt > 1)
                {
                    await Task.Delay(attempt == 2 ? 50 : 150, cancellationToken);
                    Result<Order> retryOrder = Order.Create(
                        request.OrderUserId,
                        previewCart.CustomerId,
                        now,
                        previewCart.StoreId,
                        request.OrderUserId,
                        request.VisitId,
                        CheckoutOrderIdentity.FromCheckoutKey(request.ActorUserId, request.CartId, request.IdempotencyKey));
                    if (retryOrder.IsFailure)
                    {
                        persisted = Result.Failure<CheckoutResponse>(retryOrder.Error);
                        break;
                    }

                    order = retryOrder.Value;
                }

                persisted = await PersistWithActiveStoreAsync(
                    request, evaluated.Value, notes, payment.Value, delivery.Value, context.Value, order, reservation, cancellationToken);
                if (persisted.IsSuccess
                    || persisted.Error.Code != "Inventory.ConcurrencyConflict"
                    || attempt == 3)
                {
                    break;
                }
            }
        }
        catch (Exception exception)
        {
            persistWatch.Stop();
            logger.LogWarning(
                exception,
                "Checkout persist threw after discount reservation: CartId={CartId}, OrderId={OrderId}, ReservationId={ReservationId}, FailureStage={FailureStage}, PersistMs={PersistMs}",
                request.CartId,
                order.Id,
                reservation.ReservationId,
                "persist",
                persistWatch.ElapsedMilliseconds);
            Result<CheckoutResponse>? recovered = await RecoverReservationAfterPersistFailureAsync(order, reservation);
            if (recovered is not null)
            {
                return recovered;
            }

            throw new InvalidOperationException(
                $"Checkout persist failed after discount reservation for order {order.Id}.",
                exception);
        }

        persistWatch.Stop();

        if (persisted.IsFailure)
        {
            logger.LogWarning(
                "Checkout persist failed after discount reservation: CartId={CartId}, OrderId={OrderId}, ReservationId={ReservationId}, FailureCode={FailureCode}, FailureStage={FailureStage}, PersistMs={PersistMs}",
                request.CartId,
                order.Id,
                reservation.ReservationId,
                persisted.Error.Code,
                "persist",
                persistWatch.ElapsedMilliseconds);
            Result<CheckoutResponse>? recovered = await RecoverReservationAfterPersistFailureAsync(order, reservation);
            return recovered ?? persisted;
        }

        try
        {
            var commitWatch = Stopwatch.StartNew();
            EngagementReservationCommitResult committed = await engagement.CommitReservationAsync(
                reservation.ReservationId,
                order.Id,
                CancellationToken.None);
            commitWatch.Stop();
            if (committed.Succeeded)
            {
                if (logger.IsEnabled(LogLevel.Information))
                {
                    logger.LogInformation(
                        "Checkout completed: CartId={CartId}, OrderId={OrderId}, ReservationId={ReservationId}, CartLoadMs={CartLoadMs}, PrepareMs={PrepareMs}, ReserveMs={ReserveMs}, PersistMs={PersistMs}, CommitMs={CommitMs}, TotalMs={TotalMs}, FailureStage={FailureStage}",
                        request.CartId,
                        order.Id,
                        reservation.ReservationId,
                        cartWatch.ElapsedMilliseconds,
                        prepareWatch.ElapsedMilliseconds,
                        reserveWatch.ElapsedMilliseconds,
                        persistWatch.ElapsedMilliseconds,
                        commitWatch.ElapsedMilliseconds,
                        checkoutWatch.ElapsedMilliseconds,
                        "none");
                }

                return persisted;
            }

            logger.LogWarning("Discount commit for order {OrderId} is pending: {ErrorCode}", order.Id, committed.ErrorCode);
            return CheckoutResponse.PendingDiscountCommit(order.Id);
        }
        catch (Exception exception) when (exception is not OperationCanceledException || exception is TaskCanceledException)
        {
            logger.LogWarning(exception, "Discount commit for order {OrderId} is pending", order.Id);
            return CheckoutResponse.PendingDiscountCommit(order.Id);
        }
    }

    private async Task<Result<CheckoutResponse>?> RecoverReservationAfterPersistFailureAsync(
        Order order,
        CheckoutDiscountReservation reservation)
    {
        try
        {
            if (await orders.ExistsAsync(order.Id, CancellationToken.None))
            {
                logger.LogWarning(
                    "Order {OrderId} exists after checkout persistence reported failure; discount commit remains pending",
                    order.Id);
                return CheckoutResponse.PendingDiscountCommit(order.Id);
            }
        }
        catch (Exception exception)
        {
            logger.LogWarning(
                exception,
                "Could not verify whether order {OrderId} persisted; reservation {ReservationId} will be reconciled",
                order.Id,
                reservation.ReservationId);
            return null;
        }

        try
        {
            EngagementReservationCommitResult released = await engagement.ReleaseReservationAsync(
                reservation.ReservationId,
                order.Id,
                CancellationToken.None);
            if (!released.Succeeded)
            {
                logger.LogError(
                    "Discount reservation {ReservationId} could not be released after order {OrderId} failed to save: {ErrorCode}",
                    reservation.ReservationId,
                    order.Id,
                    released.ErrorCode);
            }
        }
        catch (Exception exception)
        {
            logger.LogError(
                exception,
                "Discount reservation {ReservationId} could not be released after order {OrderId} failed to save",
                reservation.ReservationId,
                order.Id);
        }

        return null;
    }

    private static EngagementCartPriceLine ToEngagementLine(DiscountQuoteLine line) =>
        new(
            line.ItemId,
            line.ProductId,
            line.VendorId,
            line.Quantity,
            line.UnitPriceMinorUnits,
            line.PiecesPerCarton,
            line.CategoryIds,
            line.VendorBranchId);

    private static CheckoutDiscountReservation ToCheckoutReservation(
        EngagementDiscountReservationResult reserved) =>
        new(
            reserved.ReservationId,
            reserved.OrderId,
            reserved.State,
            reserved.ExpiresAtUtc,
            reserved.Replayed,
            InProcessEngagementDiscountClient.MapQuote(reserved.Quote!));

    private Task<Result<CheckoutResponse>> PersistWithActiveStoreAsync(
        CheckoutCartCommand request, EvaluatedIdempotency evaluated, string notes, Guid paymentMethodId, Guid deliveryMethodId,
        CheckoutContext preview, Order order, CheckoutDiscountReservation reservation, CancellationToken cancellationToken)
        => checkoutCustomers.WithActiveStoreAsync(order.CustomerId, order.StoreId.GetValueOrDefault(),
            gateToken => unitOfWork.ExecuteSerializableAsync(
                ct => OrderingIdempotency.ExecuteWithinTransactionAsync(operations, IdempotencyDecision.Proceed() with { Definition = evaluated.Definition },
                    (claim, token) => PersistAsync(request, claim, notes, paymentMethodId, deliveryMethodId, preview, order, reservation, token),
                    (replayId, token) => Task.FromResult(Result.Failure<CheckoutResponse>(CartErrors.Conflict)), ct),
                CartErrors.ConcurrencyConflict, CartErrors.Conflict, gateToken), cancellationToken);

    private async Task<Result<CheckoutResponse>> PersistAsync(
        CheckoutCartCommand request,
        Action<Guid> claim,
        string notes,
        Guid paymentMethodId,
        Guid deliveryMethodId,
        CheckoutContext preview,
        Order order,
        CheckoutDiscountReservation reservation,
        CancellationToken cancellationToken)
    {
        Cart? cart = await carts.GetOwnedAsync(request.ActorUserId, request.CartId, cancellationToken);
        if (cart is null)
        {
            return Result.Failure<CheckoutResponse>(CartErrors.NotFound(request.CartId));
        }

        Result version = RowVersionParser.EnsureMatch(cart.RowVersion, request.CartRowVersion);
        if (version.IsFailure)
        {
            return Result.Failure<CheckoutResponse>(version.Error);
        }

        IReadOnlyList<CartItem> freshItems = await carts.ListItemsAsync(request.CartId, cancellationToken);
        Result<IReadOnlyList<CartItem>> scoped = CheckoutWorkflow.SelectItems(
            freshItems,
            request.VendorId,
            request.VendorBranchId);
        if (scoped.IsFailure)
        {
            // Preflight already saw items; empty scope here means a concurrent checkout won.
            return Result.Failure<CheckoutResponse>(
                scoped.Error == CartErrors.Empty
                    ? CartErrors.ConcurrencyConflict
                    : scoped.Error);
        }

        DateTime now = dateTimeProvider.UtcNow;
        Result itemsValid = CartPricing.ValidateItems(scoped.Value, now);
        if (itemsValid.IsFailure)
        {
            return Result.Failure<CheckoutResponse>(
                itemsValid.Error == CartErrors.Empty
                    ? CartErrors.ConcurrencyConflict
                    : itemsValid.Error);
        }

        if (CartPricing.ItemsFingerprint(scoped.Value) != preview.SnapshotFingerprint)
        {
            return Result.Failure<CheckoutResponse>(CartErrors.ConcurrencyConflict);
        }

        Result<IReadOnlyList<VerifiedQuote>> livePrices = await CheckoutWorkflow.RecheckLivePricesAsync(
            cart,
            scoped.Value,
            pricing,
            request.BearerToken,
            cancellationToken,
            request.PricingUserId,
            request.IsVisitorSession);
        if (livePrices.IsFailure)
        {
            return Result.Failure<CheckoutResponse>(livePrices.Error);
        }

        IReadOnlyList<PaymentMethod> commitPayments = await payments.ListAsync(cancellationToken);
        IReadOnlyList<DeliveryMethod> commitDeliveries = await deliveries.ListAsync(cancellationToken);
        Result<Guid> commitPayment = CheckoutMethodResolver.ResolvePayment(commitPayments, paymentMethodId);
        if (commitPayment.IsFailure)
        {
            return Result.Failure<CheckoutResponse>(commitPayment.Error);
        }

        Result<Guid> commitDelivery = CheckoutMethodResolver.ResolveDelivery(commitDeliveries, deliveryMethodId);
        if (commitDelivery.IsFailure)
        {
            return Result.Failure<CheckoutResponse>(commitDelivery.Error);
        }

        Result commitProductMethods = CartPricing.ValidateMethodRestrictions(
            preview.Facts.Values,
            commitPayment.Value,
            commitDelivery.Value);
        if (commitProductMethods.IsFailure)
        {
            return Result.Failure<CheckoutResponse>(commitProductMethods.Error);
        }

        Result commitAudienceMethods = CartPricing.ValidateAudienceMethodRestrictions(
            preview.Audience,
            commitPayment.Value,
            commitDelivery.Value);
        if (commitAudienceMethods.IsFailure)
        {
            return Result.Failure<CheckoutResponse>(commitAudienceMethods.Error);
        }

        Result commitVendorMethods = CartPricing.ValidateVendorMethodRestrictions(
            livePrices.Value,
            commitPayment.Value,
            commitDelivery.Value);
        if (commitVendorMethods.IsFailure)
        {
            return Result.Failure<CheckoutResponse>(commitVendorMethods.Error);
        }

        var allocation = reservation.Quote.Applied
            .SelectMany(x => x.Allocations)
            .GroupBy(x => x.ItemId)
            .ToDictionary(x => x.Key, x => x.Sum(v => v.AmountMinorUnits));

        for (int i = 0; i < scoped.Value.Count; i++)
        {
            CartItem item = scoped.Value[i];
            long lineDiscount = allocation.GetValueOrDefault(item.Id);
            CatalogDiscountFacts fact = preview.Facts[item.ProductId];
            VerifiedQuote quote = preview.QuotesByVendorProduct[item.VendorProductId];
            Result<long> unitCost = CartPricing.ToMinorUnits(quote.UnitCost, quote.Currency);
            if (unitCost.IsFailure)
            {
                return Result.Failure<CheckoutResponse>(unitCost.Error);
            }

            // Cart unit is tax-inclusive when TaxPercent > 0; order/quote math is exclusive.
            long unitNet = TaxInclusivePricing.NetMinorUnits(item.UnitPriceMinorUnits, fact.TaxPercent);
            long netSubtotal = checked(unitNet * item.Quantity);
            Result<long> tax = CheckoutTaxCalculator.Calculate(
                netSubtotal,
                lineDiscount,
                fact.TaxPercent);

            if (tax.IsFailure)
            {
                return Result.Failure<CheckoutResponse>(tax.Error);
            }

            Result added = order.AddQuotedLine(
                item.ProductId,
                item.VendorProductId,
                item.PriceId,
                item.Quantity,
                unitNet,
                item.Currency,
                item.PricedAtUtc,
                item.PriceValidFromUtc,
                item.PriceValidUntilUtc,
                item.VendorBranchId,
                unitCost.Value,
                quote.PricingSource,
                quote.PricingReference,
                fact.ProductName,
                fact.ProductSku,
                fact.Unit,
                quote.VendorName,
                lineDiscount,
                fact.TaxPercent,
                tax.Value);

            if (added.IsFailure)
            {
                return Result.Failure<CheckoutResponse>(added.Error);
            }
        }

        Result gifts = await ApplyVolumeGiftsAsync(
            request,
            cart,
            scoped.Value,
            order,
            reservation,
            preview,
            paymentMethodId,
            now,
            cancellationToken);
        if (gifts.IsFailure)
        {
            return Result.Failure<CheckoutResponse>(gifts.Error);
        }

        if (order.SubtotalMinorUnits != reservation.Quote.SubtotalMinorUnits
            || order.DiscountMinorUnits != reservation.Quote.DiscountMinorUnits
            || reservation.Quote.TotalMinorUnits != order.SubtotalMinorUnits - order.DiscountMinorUnits)
        {
            return Result.Failure<CheckoutResponse>(OrderingErrors.DiscountTotalsMismatch);
        }

        if (order.Lines.Any(x => x.DiscountMinorUnits < 0 || x.DiscountMinorUnits > checked(x.UnitPriceMinorUnits * x.Quantity)))
        {
            return Result.Failure<CheckoutResponse>(OrderingErrors.DiscountAllocationInvalid);
        }

        string[] vendorNames = order.Lines.Select(x => x.VendorNameSnapshot).Distinct(StringComparer.Ordinal).ToArray();
        CustomerDiscountFacts audience = preview.Audience;
        order.CaptureCheckoutSnapshot(
            CheckoutDeliverySnapshotPolicy.Capture(audience.DeliveryAddressSnapshot),
            audience.RecipientName,
            audience.RecipientPhone,
            audience.CustomerName,
            audience.StoreName,
            string.Join(", ", vendorNames),
            audience.CustomerNationalCode,
            audience.CustomerEconomicCode,
            audience.CustomerAddress,
            audience.CustomerPostalCode,
            audience.StoreAddress);

        order.AttachDiscountReservation(reservation.ReservationId);
        if (stockReservation.IsDistributorAtomicReservationEnabled)
        {
            order.SetInventoryReservationMode(InventoryReservationMode.DistributorAtomic);
        }

        Result submitted = order.Submit();
        if (submitted.IsFailure)
        {
            return Result.Failure<CheckoutResponse>(submitted.Error);
        }

        orders.Add(order);

        var createdVendorOrders = new List<VendorOrder>();
        foreach (IGrouping<Guid?, OrderLine> group in order.Lines.GroupBy(x => x.VendorBranchId))
        {
            if (!group.Key.HasValue)
            {
                return Result.Failure<CheckoutResponse>(CartErrors.OfferSnapshotIncomplete);
            }

            long vendorSubtotal = group.Sum(x => checked(x.UnitPriceMinorUnits * x.Quantity));
            Result<VendorOrder> vendorOrder = VendorOrder.Create(
                order.Id,
                group.Key.Value,
                paymentMethodId,
                deliveryMethodId,
                vendorSubtotal,
                notes,
                now);

            if (vendorOrder.IsFailure)
            {
                return Result.Failure<CheckoutResponse>(vendorOrder.Error);
            }

            Result snapshot = vendorOrder.Value.SetFinancialSnapshot(
                group.Sum(x => x.DiscountMinorUnits),
                group.Sum(x => x.TaxMinorUnits));

            if (snapshot.IsFailure)
            {
                return Result.Failure<CheckoutResponse>(snapshot.Error);
            }

            vendorOrders.Add(vendorOrder.Value);
            createdVendorOrders.Add(vendorOrder.Value);
        }

        claim(order.Id);

        HashSet<Guid> consumedIds = [.. scoped.Value.Select(item => item.Id)];
        CartItem[] consumed = cart.Items.Where(item => consumedIds.Contains(item.Id)).ToArray();
        if (consumed.Length > 0)
        {
            carts.RemoveItems(consumed);
            foreach (CartItem item in consumed)
            {
                cart.RemoveItem(item);
            }
        }

        if (cart.Items.Count == 0)
        {
            Result coupons = cart.SetCoupons([], now);
            if (coupons.IsFailure)
            {
                return Result.Failure<CheckoutResponse>(coupons.Error);
            }
        }

        cart.Touch(now);

        if (order.InventoryReservationMode == InventoryReservationMode.DistributorAtomic)
        {
            Result reservedStock = await stockReservation.ReserveAsync(order, createdVendorOrders, cancellationToken);
            if (reservedStock.IsFailure)
            {
                return Result.Failure<CheckoutResponse>(reservedStock.Error);
            }

            return CheckoutResponse.Submitted(order.Id);
        }

        return CheckoutResponse.PendingReservation(order.Id);
    }

    private async Task<Result> ApplyVolumeGiftsAsync(
        CheckoutCartCommand request,
        Cart cart,
        IReadOnlyList<CartItem> items,
        Order order,
        CheckoutDiscountReservation reservation,
        CheckoutContext context,
        Guid paymentMethodId,
        DateTime now,
        CancellationToken cancellationToken)
    {
        CheckoutVolumeReward[] gifts =
        [
            .. reservation.Quote.VolumeRewards.Where(reward =>
                string.Equals(reward.RewardKind, "GiftChoice", StringComparison.Ordinal))
        ];
        if (gifts.Length == 0)
        {
            return Result.Success();
        }

        Guid? branch = request.VendorBranchId is Guid requested && requested != Guid.Empty
            ? requested
            : null;
        if (branch is null && items.Select(item => item.VendorBranchId).Distinct().Count() == 1)
        {
            branch = items[0].VendorBranchId;
        }
        if (branch is not Guid vendorBranchId)
        {
            return Result.Failure(CartErrors.VendorBranchRequired);
        }

        IReadOnlyList<CartVolumeGiftChoice> choices = await carts.ListVolumeGiftChoicesAsync(
            cart.Id,
            vendorBranchId,
            cancellationToken);
        var committed = new Dictionary<Guid, int>();
        foreach (CheckoutVolumeReward reward in gifts.OrderBy(reward => reward.DiscountId))
        {
            VolumeGiftStockResult stock = await VolumeGiftStock.EvaluateAsync(
                reward,
                items,
                cart.StoreId,
                vendorBranchId,
                cart.CustomerId,
                request.BearerToken,
                pricing,
                inventory,
                cancellationToken,
                committed,
                request.PricingUserId,
                request.IsVisitorSession);

            CartVolumeGiftChoice? choice = choices.FirstOrDefault(item => item.DiscountId == reward.DiscountId);
            VolumeGiftCheckoutAction action = VolumeGiftCheckout.Decide(reward, choice, stock.States,
                VolumeGiftCheckout.Fingerprint(cart, context, reward, paymentMethodId));
            switch (action)
            {
                case VolumeGiftCheckoutAction.None:
                case VolumeGiftCheckoutAction.ConfirmWaiver:
                    orders.InsertVolumeGiftDecision(OrderVolumeGiftDecision.Confirmed(
                        order.Id, vendorBranchId, reward.DiscountId, reward.TierId, null, waived: true));
                    break;
                case VolumeGiftCheckoutAction.ConfirmGift:
                    Result lines = await AddGiftLinesAsync(
                        request, cart, order, reward, choice!, stock, vendorBranchId, now, cancellationToken);
                    if (lines.IsFailure)
                    {
                        return lines;
                    }

                    VolumeGiftCheckout.AddDemand(committed, reward.GiftOptions.Single(option => option.OptionId == choice!.OptionId));
                    orders.InsertVolumeGiftDecision(OrderVolumeGiftDecision.Confirmed(
                        order.Id, vendorBranchId, reward.DiscountId, reward.TierId, choice!.OptionId, waived: false));
                    break;
                case VolumeGiftCheckoutAction.RequireSelection:
                    return Result.Failure(OrderingErrors.VolumeGiftSelectionRequired);
                case VolumeGiftCheckoutAction.RequireWaiver:
                    return Result.Failure(OrderingErrors.VolumeGiftWaiverRequired);
                case VolumeGiftCheckoutAction.SelectionStale:
                    return Result.Failure(OrderingErrors.VolumeGiftSelectionStale);
                case VolumeGiftCheckoutAction.InventoryError:
                    return Result.Failure(OrderingErrors.VolumeGiftInventoryFailed);
            }
        }

        return Result.Success();
    }

    private async Task<Result> AddGiftLinesAsync(
        CheckoutCartCommand request,
        Cart cart,
        Order order,
        CheckoutVolumeReward reward,
        CartVolumeGiftChoice choice,
        VolumeGiftStockResult stock,
        Guid vendorBranchId,
        DateTime now,
        CancellationToken cancellationToken)
    {
        CheckoutVolumeGiftOption? option = reward.GiftOptions.FirstOrDefault(item => item.OptionId == choice.OptionId);
        if (option is null || cart.StoreId is not Guid storeId)
        {
            return Result.Failure(OrderingErrors.VolumeGiftSelectionStale);
        }

        Guid[] productIds = [.. option.Items.Select(item => item.ProductId).Distinct()];
        Result<IReadOnlyList<CatalogProductDiscountFacts>> facts = await CatalogDiscountFactsBatch.LoadAsync(
            catalog,
            productIds,
            cart.CustomerId,
            storeId,
            request.ActorUserId,
            cancellationToken);
        Dictionary<Guid, CatalogProductDiscountFacts> byProduct = facts.IsSuccess
            ? facts.Value.ToDictionary(fact => fact.ProductId)
            : [];
        string currency = order.Lines.FirstOrDefault()?.Currency ?? "IRR";
        foreach (IGrouping<Guid, CheckoutVolumeGiftItem> product in option.Items.GroupBy(item => item.ProductId))
        {
            int quantity = product.Sum(item => item.Quantity);
            if (!stock.Offers.TryGetValue((option.OptionId, product.Key), out PricingVerifiedOffer? offer))
            {
                return Result.Failure(OrderingErrors.VolumeGiftSelectionStale);
            }

            byProduct.TryGetValue(product.Key, out CatalogProductDiscountFacts? fact);
            string unit = product.Select(item => item.Unit).FirstOrDefault(text => !string.IsNullOrWhiteSpace(text))
                ?? fact?.Unit
                ?? string.Empty;
            Result added = order.AddQuotedLine(
                product.Key,
                offer.VendorProductId,
                Guid.Empty,
                quantity,
                0,
                currency,
                now,
                now,
                null,
                vendorBranchId,
                0,
                "volume_gift",
                $"volume-gift:{reward.DiscountId:N}:{reward.TierId:N}:{option.OptionId:N}",
                fact?.ProductName ?? string.Empty,
                fact?.ProductSku ?? string.Empty,
                unit,
                offer.VendorName,
                0,
                0,
                0);
            if (added.IsFailure)
            {
                return added;
            }
        }

        return Result.Success();
    }
}
