using OrderPro.Modules.Ordering.Domain;
using OrderPro.Modules.Ordering.Domain.Carts;
using OrderPro.Modules.Ordering.Domain.Carts.CartItems;
using OrderPro.Modules.Ordering.Domain.Checkout;
using OrderPro.Modules.Ordering.Domain.DeliveryMethods;
using OrderPro.Modules.Ordering.Domain.PaymentMethods;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Ordering.Application.Abstractions.Catalog;
using OrderPro.Modules.Ordering.Application.Abstractions.Customers;
using OrderPro.Modules.Ordering.Application.Abstractions.Engagement;
using OrderPro.Modules.Ordering.Application.Abstractions.Idempotency;
using OrderPro.Modules.Ordering.Application.Abstractions.Pricing;

namespace OrderPro.Modules.Ordering.Application.Carts.Commands.PreviewCheckout;

internal sealed class PreviewCheckoutCommandHandler(
    ICartRepository carts,
    IPaymentMethodRepository payments,
    IDeliveryMethodRepository deliveries,
    ICustomerRuleClient customerRules,
    ICatalogRuleClient catalogRules,
    IPricingQuoteClient pricing,
    IVendorBranchLookupClient vendorBranches,
    IEngagementDiscountClient discounts,
    IDateTimeProvider dateTimeProvider) : ICommandHandler<PreviewCheckoutCommand, CheckoutPreviewResponse>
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
            vendorBranches,
            request.BearerToken,
            cancellationToken);
        if (branchesActive.IsFailure)
        {
            return Result.Failure<CheckoutPreviewResponse>(branchesActive.Error);
        }

        DateTime now = dateTimeProvider.UtcNow;
        Result<CheckoutContext> context = await CheckoutWorkflow.PrepareAsync(
            cart,
            scoped.Value,
            customerRules,
            catalogRules,
            pricing,
            request.BearerToken,
            now,
            cancellationToken);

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

        Result<CheckoutDiscountQuote> quote = await discounts.QuoteAsync(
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
            deliveryMethods.Select(method => new CheckoutMethodRef(method.Id, method.Name)).ToArray());
    }
}
