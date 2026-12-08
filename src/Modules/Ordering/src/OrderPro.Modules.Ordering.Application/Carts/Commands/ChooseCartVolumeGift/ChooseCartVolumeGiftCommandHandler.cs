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
    string CartRowVersion) : ICommand;

internal sealed class ChooseCartVolumeGiftCommandHandler(
    ICartRepository carts,
    ICustomerApi customers,
    ICatalogApi catalog,
    IPricingApi pricing,
    IInventoryApi inventory,
    IEngagementApi engagement,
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
            cancellationToken);
        if (context.IsFailure)
        {
            return Result.Failure(context.Error);
        }

        EngagementCartPricingResult quoted = await engagement.QuoteCartAsync(
            cart.CustomerId,
            context.Value.Audience.CustomerCategoryIds,
            context.Value.Audience.StoreCategoryIds,
            cart.CouponCodes.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries),
            [.. context.Value.QuoteLines.Select(line => new EngagementCartPriceLine(
                line.ItemId,
                line.ProductId,
                line.VendorId,
                line.Quantity,
                line.UnitPriceMinorUnits,
                line.PiecesPerCarton,
                line.CategoryIds,
                line.VendorBranchId))],
            cancellationToken: cancellationToken);
        if (!quoted.Succeeded || quoted.Quote is null)
        {
            return Result.Failure(OrderingErrors.DiscountQuoteFailed);
        }

        EngagementVolumeReward? reward = quoted.Quote.VolumeRewards.FirstOrDefault(item =>
            item.DiscountId == request.DiscountId
            && string.Equals(item.RewardKind, "GiftChoice", StringComparison.Ordinal));
        if (reward is null)
        {
            return Result.Failure(OrderingErrors.VolumeGiftChoiceInvalid);
        }

        if (!request.Waived
            && (request.OptionId is not Guid optionId
                || reward.GiftOptions.All(option => option.OptionId != optionId)))
        {
            return Result.Failure(OrderingErrors.VolumeGiftChoiceInvalid);
        }

        CheckoutVolumeReward checkoutReward = new(
            reward.DiscountId,
            reward.VendorId,
            reward.TierId,
            reward.Basis,
            reward.RewardKind,
            reward.Percent,
            reward.FixedAmountMinorUnits,
            [.. reward.GiftOptions.Select(option => new CheckoutVolumeGiftOption(
                option.OptionId,
                [.. option.Items.Select(item => new CheckoutVolumeGiftItem(item.ProductId, item.Quantity, item.Unit))]))]);
        Result<IReadOnlyDictionary<Guid, VolumeGiftOptionAvailability>> states = await VolumeGiftStock.EvaluateAsync(
            checkoutReward,
            scoped.Value,
            cart.StoreId,
            request.VendorBranchId,
            cart.CustomerId,
            request.BearerToken,
            pricing,
            inventory,
            cancellationToken);
        if (states.IsFailure)
        {
            return Result.Failure(states.Error);
        }

        if (request.Waived)
        {
            bool selectable = states.Value.Values.Any(state => state == VolumeGiftOptionAvailability.Available);
            bool inventoryError = states.Value.Values.Any(state => state == VolumeGiftOptionAvailability.InventoryError);
            if (inventoryError)
            {
                return Result.Failure(OrderingErrors.VolumeGiftInventoryFailed);
            }

            if (selectable)
            {
                return Result.Failure(OrderingErrors.VolumeGiftSelectionRequired);
            }
        }
        else if (request.OptionId is not Guid selectedOption
            || states.Value.GetValueOrDefault(selectedOption) != VolumeGiftOptionAvailability.Available)
        {
            if (request.OptionId is Guid selected
                && states.Value.GetValueOrDefault(selected) == VolumeGiftOptionAvailability.InventoryError)
            {
                return Result.Failure(OrderingErrors.VolumeGiftInventoryFailed);
            }

            return Result.Failure(OrderingErrors.VolumeGiftSelectionStale);
        }

        Result<CartVolumeGiftChoice> created = CartVolumeGiftChoice.Create(
            cart.Id,
            request.VendorBranchId,
            reward.DiscountId,
            reward.TierId,
            request.OptionId,
            request.Waived,
            dateTimeProvider.UtcNow);
        if (created.IsFailure)
        {
            return Result.Failure(created.Error);
        }

        carts.UpsertVolumeGiftChoice(created.Value);
        return await unitOfWork.SaveAsync(CartErrors.ConcurrencyConflict, CartErrors.Conflict, cancellationToken);
    }
}
