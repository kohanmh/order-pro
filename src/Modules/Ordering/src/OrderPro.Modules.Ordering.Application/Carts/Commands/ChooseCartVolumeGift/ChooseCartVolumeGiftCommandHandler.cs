using OrderPro.Modules.Ordering.Application.Abstractions.Catalog;
using OrderPro.Modules.Ordering.Application.Abstractions.Customers;
using OrderPro.Modules.Ordering.Application.Abstractions.Data;
using OrderPro.Modules.Ordering.Application.Abstractions.Engagement;
using OrderPro.Modules.Ordering.Application.Abstractions.Idempotency;
using OrderPro.Modules.Ordering.Application.Abstractions.Pricing;
using OrderPro.Modules.Ordering.Application.Carts;
using OrderPro.Modules.Ordering.Application.Carts.Commands.CheckoutCart;
using OrderPro.Modules.Ordering.Domain.Carts;
using OrderPro.Modules.Ordering.Domain.Carts.CartItems;
using OrderPro.Modules.Ordering.Domain.Carts.CartVolumeGiftChoices;
using OrderPro.Modules.Catalog.PublicApi;
using OrderPro.Modules.Customers.PublicApi;
using OrderPro.Modules.Engagement.PublicApi;
using OrderPro.Modules.Inventory.PublicApi;
using OrderPro.Modules.Pricing.PublicApi;

namespace OrderPro.Modules.Ordering.Application.Carts.Commands.ChooseCartVolumeGift;

public sealed record ChooseCartVolumeGiftCommand(
    Guid ActorUserId,
    string BearerToken,
    Guid CartId,
    Guid VendorBranchId,
    Guid DiscountId,
    Guid? OptionId,
    bool Waived,
    string CartRowVersion,
    Guid? PaymentMethodId = null,
    Guid? TierId = null,
    Guid PricingUserId = default,
    bool IsVisitorSession = false) : ICommand;

internal sealed class ChooseCartVolumeGiftCommandHandler(
    ICartCommandRepository carts,
    ICustomerStoreAccessApi customers,
    ICatalogQueryApi catalog,
    IPricingQueryApi pricing,
    IInventoryAvailabilityApi inventory,
    IEngagementPricingApi engagement,
    IUnitOfWork unitOfWork,
    IDateTimeProvider dateTimeProvider) : ICommandHandler<ChooseCartVolumeGiftCommand>
{
    public async Task<Result> Handle(ChooseCartVolumeGiftCommand request, CancellationToken cancellationToken)
    {
        Cart? cart = await carts.GetOwnedAsync(request.ActorUserId, request.CartId, cancellationToken);
        if (cart is null)
        {
            return Result.Failure(CartErrors.NotFound(request.CartId));
        }

        Result version = RowVersionParser.EnsureMatch(cart.RowVersion, request.CartRowVersion);
        if (version.IsFailure)
        {
            return version;
        }

        Result<IReadOnlyList<CartItem>> scoped = CheckoutWorkflow.SelectItems(
            cart.Items,
            vendorId: null,
            request.VendorBranchId);
        if (scoped.IsFailure)
        {
            return Result.Failure(scoped.Error);
        }

        Result<CheckoutContext> context = await CheckoutWorkflow.PrepareAsync(
            cart,
            scoped.Value,
            customers,
            request.ActorUserId,
            catalog,
            pricing,
            request.BearerToken,
            dateTimeProvider.UtcNow,
            cancellationToken,
            request.PricingUserId,
            request.IsVisitorSession);
        if (context.IsFailure)
        {
            return Result.Failure(context.Error);
        }

        Result<CheckoutDiscountQuote> quoted = await new InProcessEngagementDiscountClient(engagement).QuoteAsync(
            cart.CustomerId,
            context.Value.Audience.CustomerCategoryIds,
            context.Value.Audience.StoreCategoryIds,
            cart.CouponCodes.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries),
            context.Value.QuoteLines, request.BearerToken, cancellationToken, request.PaymentMethodId);
        if (quoted.IsFailure)
        {
            return Result.Failure(OrderingErrors.DiscountQuoteFailed);
        }

        CheckoutVolumeReward? reward = quoted.Value.VolumeRewards.FirstOrDefault(item =>
            item.DiscountId == request.DiscountId
            && string.Equals(item.RewardKind, "GiftChoice", StringComparison.Ordinal));
        if (reward is null || request.TierId is Guid expectedTier && expectedTier != reward.TierId)
        {
            return Result.Failure(OrderingErrors.VolumeGiftChoiceInvalid);
        }

        if (!request.Waived
            && (request.OptionId is not Guid optionId
                || reward.GiftOptions.All(option => option.OptionId != optionId)))
        {
            return Result.Failure(OrderingErrors.VolumeGiftChoiceInvalid);
        }

        IReadOnlyList<CartVolumeGiftChoice> choices = await carts.ListVolumeGiftChoicesAsync(
            cart.Id, request.VendorBranchId, cancellationToken);
        var committed = new Dictionary<Guid, int>();
        foreach (CheckoutVolumeReward preceding in quoted.Value.VolumeRewards
            .Where(item => item.RewardKind == "GiftChoice" && item.DiscountId.CompareTo(reward.DiscountId) < 0)
            .OrderBy(item => item.DiscountId))
        {
            CartVolumeGiftChoice? decision = choices.FirstOrDefault(choice => choice.DiscountId == preceding.DiscountId);
            if (decision?.OptionId is not Guid priorOptionId)
            {
                continue;
            }

            VolumeGiftStockResult precedingStock = await VolumeGiftStock.EvaluateAsync(
                preceding, scoped.Value, cart.StoreId, request.VendorBranchId, cart.CustomerId,
                request.BearerToken, pricing, inventory, cancellationToken, committed,
                request.PricingUserId, request.IsVisitorSession);
            string basis = VolumeGiftCheckout.Fingerprint(cart, context.Value, preceding, request.PaymentMethodId);
            if (VolumeGiftCheckout.Decide(preceding, decision, precedingStock.States, basis) == VolumeGiftCheckoutAction.ConfirmGift)
            {
                VolumeGiftCheckout.AddDemand(committed, preceding.GiftOptions.Single(option => option.OptionId == priorOptionId));
            }
        }

        VolumeGiftStockResult stock = await VolumeGiftStock.EvaluateAsync(
            reward,
            scoped.Value,
            cart.StoreId,
            request.VendorBranchId,
            cart.CustomerId,
            request.BearerToken,
            pricing,
            inventory,
            cancellationToken,
            committed,
            request.PricingUserId,
            request.IsVisitorSession);
        if (request.Waived)
        {
            if (reward.GiftOptions.Any(option => stock.States.GetValueOrDefault(option.OptionId,
                    VolumeGiftOptionAvailability.InventoryError) == VolumeGiftOptionAvailability.Available))
            {
                return Result.Failure(OrderingErrors.VolumeGiftSelectionRequired);
            }

            if (reward.GiftOptions.Count == 0 || reward.GiftOptions.Any(option => stock.States.GetValueOrDefault(option.OptionId,
                    VolumeGiftOptionAvailability.InventoryError) == VolumeGiftOptionAvailability.InventoryError))
            {
                return Result.Failure(OrderingErrors.VolumeGiftInventoryFailed);
            }
        }
        else if (request.OptionId is not Guid selectedOption
            || stock.States.GetValueOrDefault(selectedOption, VolumeGiftOptionAvailability.InventoryError) != VolumeGiftOptionAvailability.Available)
        {
            if (request.OptionId is Guid selected
                && stock.States.GetValueOrDefault(selected, VolumeGiftOptionAvailability.InventoryError) == VolumeGiftOptionAvailability.InventoryError)
            {
                return Result.Failure(OrderingErrors.VolumeGiftInventoryFailed);
            }

            return Result.Failure(OrderingErrors.VolumeGiftSelectionStale);
        }

        DateTime now = dateTimeProvider.UtcNow;
        string fingerprint = VolumeGiftCheckout.Fingerprint(cart, context.Value, reward, request.PaymentMethodId);
        Result<CartVolumeGiftChoice> created = CartVolumeGiftChoice.Create(
            cart.Id,
            request.VendorBranchId,
            reward.DiscountId,
            reward.TierId,
            request.OptionId,
            request.Waived,
            now,
            fingerprint);
        if (created.IsFailure)
        {
            return Result.Failure(created.Error);
        }

        if (choices.Any(choice => choice.DiscountId == reward.DiscountId && choice.TierId == reward.TierId
            && choice.OptionId == request.OptionId && choice.Waived == request.Waived
            && choice.PurchaseFingerprint == fingerprint))
        {
            return Result.Success();
        }

        carts.UpsertVolumeGiftChoice(created.Value);
        cart.Touch(now > cart.UpdatedAtUtc ? now : cart.UpdatedAtUtc.AddTicks(1));
        return await unitOfWork.SaveAsync(CartErrors.ConcurrencyConflict, CartErrors.Conflict, cancellationToken);
    }
}
