using OrderPro.Modules.Ordering.Domain.Carts;
using OrderPro.Modules.Ordering.Domain.Carts.CartItems;
using OrderPro.Modules.Ordering.Domain.Checkout;
using OrderPro.Modules.Ordering.Domain.DeliveryMethods;
using OrderPro.Modules.Ordering.Domain.PaymentMethods;
using OrderPro.Modules.Ordering.Application.Abstractions.Engagement;
using OrderPro.Modules.Ordering.Application.Abstractions.Idempotency;
using OrderPro.Modules.Ordering.Application.Carts.Commands.CheckoutCart;
using OrderPro.Modules.Ordering.Application.Orders.Queries.GetOrder;
using OrderPro.Modules.Ordering.Domain.Carts.CartVolumeGiftChoices;
using OrderPro.Modules.Catalog.PublicApi;
using OrderPro.Modules.Customers.PublicApi;
using OrderPro.Modules.Engagement.PublicApi;
using OrderPro.Modules.Inventory.PublicApi;
using OrderPro.Modules.Pricing.PublicApi;

namespace OrderPro.Modules.Ordering.Application.Carts.Commands.PreviewCheckout;

internal sealed class PreviewCheckoutCommandHandler(
    ICartCommandRepository carts,
    IPaymentMethodCommandRepository payments,
    IDeliveryMethodCommandRepository deliveries,
    ICustomerStoreAccessApi customers,
    ICatalogQueryApi catalog,
    IPricingQueryApi pricing,
    IEngagementPricingApi engagement,
    IDateTimeProvider dateTimeProvider,
    IInventoryAvailabilityApi? inventory = null) : ICommandHandler<PreviewCheckoutCommand, CheckoutPreviewResponse>
{
    public async Task<Result<CheckoutPreviewResponse>> Handle(
        PreviewCheckoutCommand request,
        CancellationToken cancellationToken)
    {
        Cart? cart = await carts.GetOwnedAsync(request.ActorUserId, request.CartId, cancellationToken);
        if (cart is null)
        {
            return Result.Failure<CheckoutPreviewResponse>(CartErrors.NotFound(request.CartId));
        }

        Result<IReadOnlyList<CartItem>> scoped = CheckoutWorkflow.SelectItems(
            cart.Items,
            request.VendorId,
            request.VendorBranchId);
        if (scoped.IsFailure)
        {
            return Result.Failure<CheckoutPreviewResponse>(scoped.Error);
        }

        Result branchesActive = await CheckoutWorkflow.EnsureVendorBranchesActiveAsync(
            scoped.Value,
            pricing,
            cancellationToken);
        if (branchesActive.IsFailure)
        {
            return Result.Failure<CheckoutPreviewResponse>(branchesActive.Error);
        }

        DateTime now = dateTimeProvider.UtcNow;
        Result<CheckoutContext> context = await CheckoutWorkflow.PrepareAsync(
            cart,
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

        if (context.IsFailure)
        {
            return Result.Failure<CheckoutPreviewResponse>(context.Error);
        }

        IReadOnlyList<PaymentMethod> paymentMethods = CheckoutAvailableMethods.Payments(
            await payments.ListAsync(cancellationToken),
            context.Value.Audience,
            context.Value.Facts.Values,
            context.Value.LiveQuotes);
        IReadOnlyList<DeliveryMethod> deliveryMethods = CheckoutAvailableMethods.Deliveries(
            await deliveries.ListAsync(cancellationToken),
            context.Value.Audience,
            context.Value.Facts.Values,
            context.Value.LiveQuotes);
        Guid? paymentMethodId = CheckoutAvailableMethods.Coerce(
            request.PaymentMethodId,
            paymentMethods.Select(x => x.Id).ToArray());
        Guid? deliveryMethodId = CheckoutAvailableMethods.Coerce(
            request.DeliveryMethodId,
            deliveryMethods.Select(x => x.Id).ToArray());
        Result methods = CheckoutWorkflow.ValidateOptionalMethods(
            context.Value,
            paymentMethods,
            deliveryMethods,
            paymentMethodId,
            deliveryMethodId);

        if (methods.IsFailure)
        {
            return Result.Failure<CheckoutPreviewResponse>(methods.Error);
        }

        if (request.MethodsOnly)
        {
            return new CheckoutPreviewResponse(
                cart.Id,
                RowVersionParser.ToBase64(cart.RowVersion),
                0, 0, 0, 0, 0,
                scoped.Value[0].Currency,
                [], [], [],
                paymentMethods.Select(method => new CheckoutMethodRef(method.Id, method.Name)).ToArray(),
                deliveryMethods.Select(method => new CheckoutMethodRef(method.Id, method.Name)).ToArray(),
                QuoteCalculated: false);
        }

        Result<CheckoutDiscountQuote> quote = await new InProcessEngagementDiscountClient(engagement)
            .QuoteAsync(
                cart.CustomerId,
                context.Value.Audience.CustomerCategoryIds,
                context.Value.Audience.StoreCategoryIds,
                cart.CouponCodes.Split(',', StringSplitOptions.RemoveEmptyEntries),
                context.Value.QuoteLines,
                request.BearerToken,
                cancellationToken,
                paymentMethodId);

        if (quote.IsFailure)
        {
            return Result.Failure<CheckoutPreviewResponse>(quote.Error);
        }

        var allocation = quote.Value.Applied
            .SelectMany(x => x.Allocations)
            .GroupBy(x => x.ItemId)
            .ToDictionary(x => x.Key, x => x.Sum(v => v.AmountMinorUnits));

        var lines = new List<CheckoutPreviewLineResponse>(scoped.Value.Count);
        for (int i = 0; i < scoped.Value.Count; i++)
        {
            CartItem item = scoped.Value[i];
            decimal taxPercent = context.Value.Facts[item.ProductId].TaxPercent;
            // Quote lines used tax-exclusive units; mirror that for subtotal/tax/total.
            long unitNet = TaxInclusivePricing.NetMinorUnits(item.UnitPriceMinorUnits, taxPercent);
            long subtotal = checked(unitNet * item.Quantity);
            long discount = allocation.GetValueOrDefault(item.Id);
            if (discount < 0 || discount > subtotal)
            {
                return Result.Failure<CheckoutPreviewResponse>(OrderingErrors.DiscountAllocationInvalid);
            }

            if (!item.VendorBranchId.HasValue)
            {
                return Result.Failure<CheckoutPreviewResponse>(CartErrors.OfferSnapshotIncomplete);
            }

            Result<long> tax = CheckoutTaxCalculator.Calculate(subtotal, discount, taxPercent);

            if (tax.IsFailure)
            {
                return Result.Failure<CheckoutPreviewResponse>(tax.Error);
            }

            string[] names =
            [
                .. quote.Value.Applied
                    .Where(applied => applied.Allocations.Any(allocation =>
                        allocation.ItemId == item.Id && allocation.AmountMinorUnits > 0))
                    .Select(applied => applied.Name)
                    .Distinct(StringComparer.Ordinal)
            ];

            lines.Add(new CheckoutPreviewLineResponse(
                item.Id,
                item.ProductId,
                item.VendorId,
                item.VendorBranchId.Value,
                item.Quantity,
                unitNet,
                subtotal,
                discount,
                tax.Value,
                checked(subtotal - discount + tax.Value),
                CartSavings.Percent(discount, subtotal),
                names));
        }

        long lineSubtotal = lines.Sum(x => x.SubtotalMinorUnits);
        long lineDiscount = lines.Sum(x => x.DiscountMinorUnits);
        long lineTax = lines.Sum(x => x.TaxMinorUnits);
        if (lineSubtotal != quote.Value.SubtotalMinorUnits
            || lineDiscount != quote.Value.DiscountMinorUnits
            || quote.Value.TotalMinorUnits != lineSubtotal - lineDiscount)
        {
            return Result.Failure<CheckoutPreviewResponse>(OrderingErrors.DiscountTotalsMismatch);
        }

        CheckoutPreviewVendorGroupResponse[] groups = lines
            .GroupBy(x => new { x.VendorId, x.VendorBranchId })
            .Select(x =>
            {
                long groupSubtotal = x.Sum(v => v.SubtotalMinorUnits);
                long groupDiscount = x.Sum(v => v.DiscountMinorUnits);
                return new CheckoutPreviewVendorGroupResponse(
                    x.Key.VendorId,
                    x.Key.VendorBranchId,
                    groupSubtotal,
                    groupDiscount,
                    x.Sum(v => v.TaxMinorUnits),
                    x.Sum(v => v.TotalMinorUnits),
                    CartSavings.Percent(groupDiscount, groupSubtotal),
                    [
                        .. x.SelectMany(v => v.AppliedDiscountNames)
                            .Distinct(StringComparer.Ordinal)
                    ]);
            })
            .ToArray();

        CheckoutPreviewAppliedDiscountResponse[] applied =
        [
            .. quote.Value.Applied
                .Where(x => x.AmountMinorUnits > 0)
                .Select(x => new CheckoutPreviewAppliedDiscountResponse(
                    x.DiscountId,
                    x.Name,
                    x.Code,
                    x.AmountMinorUnits))
        ];

        return new CheckoutPreviewResponse(
            cart.Id,
            RowVersionParser.ToBase64(cart.RowVersion),
            lineSubtotal,
            lineDiscount,
            lineTax,
            checked(lineSubtotal - lineDiscount + lineTax),
            CartSavings.Percent(lineDiscount, lineSubtotal),
            scoped.Value[0].Currency,
            applied,
            groups,
            lines,
            paymentMethods.Select(method => new CheckoutMethodRef(method.Id, method.Name)).ToArray(),
            deliveryMethods.Select(method => new CheckoutMethodRef(method.Id, method.Name)).ToArray())
        {
            VolumeGifts = await LoadVolumeGiftsAsync(
                cart,
                context.Value,
                quote.Value,
                request.BearerToken,
                paymentMethodId,
                request.PricingUserId,
                request.IsVisitorSession,
                cancellationToken)
        };
    }

    private async Task<IReadOnlyList<CheckoutPreviewVolumeGiftResponse>> LoadVolumeGiftsAsync(
        Cart cart, CheckoutContext context, CheckoutDiscountQuote quote, string bearer,
        Guid? paymentMethodId, Guid pricingUserId, bool isVisitorSession, CancellationToken cancellationToken)
    {
        Guid?[] branches = [.. context.Items.Select(item => item.VendorBranchId).Distinct()];
        CheckoutVolumeReward[] rewards = [.. quote.VolumeRewards.Where(reward => reward.RewardKind == "GiftChoice")];
        if (rewards.Length == 0 || branches is not [Guid vendorBranchId])
        {
            return [];
        }

        IReadOnlyList<CartVolumeGiftChoice> choices = await carts.ListVolumeGiftChoicesAsync(cart.Id, vendorBranchId, cancellationToken);
        Guid[] productIds = [.. rewards.SelectMany(reward => reward.GiftOptions)
            .SelectMany(option => option.Items).Select(item => item.ProductId).Distinct()];
        var products = new Dictionary<Guid, CatalogProductDisplayLookup>();
        foreach (Guid[] batch in productIds.Chunk(100))
        {
            foreach (CatalogProductDisplayLookup product in await catalog.LookupProductDisplaysAsync(batch, cancellationToken))
            {
                products[product.Id] = product;
            }
        }

        var result = new List<CheckoutPreviewVolumeGiftResponse>();
        var committed = new Dictionary<Guid, int>();
        foreach (CheckoutVolumeReward reward in rewards.OrderBy(reward => reward.DiscountId))
        {
            IReadOnlyDictionary<Guid, VolumeGiftOptionAvailability> states = inventory is null
                ? new Dictionary<Guid, VolumeGiftOptionAvailability>()
                : (await VolumeGiftStock.EvaluateAsync(reward, context.Items, cart.StoreId, vendorBranchId,
                    cart.CustomerId, bearer, pricing, inventory, cancellationToken, committed,
                    pricingUserId, isVisitorSession)).States;
            CartVolumeGiftChoice? choice = choices.FirstOrDefault(item => item.DiscountId == reward.DiscountId);
            VolumeGiftCheckoutAction action = VolumeGiftCheckout.Decide(reward, choice, states,
                VolumeGiftCheckout.Fingerprint(cart, context, reward, paymentMethodId));
            Guid? selectedId = action == VolumeGiftCheckoutAction.ConfirmGift ? choice?.OptionId : null;
            if (selectedId is Guid optionId)
            {
                VolumeGiftCheckout.AddDemand(committed, reward.GiftOptions.Single(option => option.OptionId == optionId));
            }

            CheckoutPreviewVolumeGiftOption[] options =
            [
                .. reward.GiftOptions.Select(option => new CheckoutPreviewVolumeGiftOption(
                    option.OptionId,
                    states.GetValueOrDefault(option.OptionId, VolumeGiftOptionAvailability.InventoryError).ToString(),
                    [.. option.Items.Select(item => new CheckoutPreviewVolumeGiftItem(
                        item.ProductId, products.GetValueOrDefault(item.ProductId)?.Name ?? string.Empty,
                        item.Quantity, OrderUnitDisplay.ToFa(item.Unit)))]))
            ];
            result.Add(new CheckoutPreviewVolumeGiftResponse(
                reward.DiscountId, reward.Name, reward.TierId, reward.TierMinimum, reward.Basis, vendorBranchId,
                action.ToString(), selectedId, options));
        }

        return result;
    }
}
