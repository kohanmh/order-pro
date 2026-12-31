using OrderPro.BuildingBlocks.Infrastructure.Data;
using OrderPro.Modules.Ordering.Domain.Carts;
using OrderPro.Modules.Ordering.Domain.Carts.CartItems;
using OrderPro.Modules.Ordering.Domain.Carts.CartVolumeGiftChoices;
using OrderPro.Modules.Ordering.Infrastructure.Database;

namespace OrderPro.Modules.Ordering.Infrastructure.Carts;

internal sealed class CartCommandRepository(CommandRepositoryContext<OrderingDbContext> context) : GenericCommandRepository<Cart, Guid, OrderingDbContext>(context), ICartCommandRepository
{
    public override Task<Cart?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
        LoadWithAsync(x => x.Id == id, x => x.Items, cancellationToken);

    public Task<Cart?> GetOwnedAsync(Guid userId, Guid id, CancellationToken cancellationToken = default) =>
        LoadWithAsync(x => x.Id == id && x.UserId == userId, x => x.Items, cancellationToken);

    public Task<Cart?> GetByOwnerScopeAsync(
        Guid userId,
        Guid customerId,
        Guid? storeId,
        CancellationToken cancellationToken = default) =>
        LoadWithAsync(
            x => x.UserId == userId && x.CustomerId == customerId && x.StoreId == storeId, x => x.Items, cancellationToken);

    public async Task<IReadOnlyList<Cart>> ListOwnedAsync(Guid userId, CancellationToken cancellationToken = default) =>
        await LoadDescendingWithAsync(x => x.UserId == userId, x => x.UpdatedAtUtc, cancellationToken, x => x.Items);

    public Task<CartItem?> GetItemAsync(Guid cartId, Guid itemId, CancellationToken cancellationToken = default) =>
        FirstRelatedAsync<CartItem>(x => x.CartId == cartId && x.Id == itemId, cancellationToken);

    public Task<CartItem?> GetItemByOfferAsync(
        Guid cartId,
        Guid productId,
        Guid? vendorBranchId,
        CancellationToken cancellationToken = default) =>
        FirstRelatedAsync<CartItem>(
            x => x.CartId == cartId && x.ProductId == productId && x.VendorBranchId == vendorBranchId,
            cancellationToken);

    public Task<CartItem?> GetItemByVendorProductAsync(
        Guid cartId,
        Guid vendorProductId,
        CancellationToken cancellationToken = default) =>
        FirstRelatedAsync<CartItem>(
            x => x.CartId == cartId && x.VendorProductId == vendorProductId,
            cancellationToken);

    public async Task<IReadOnlyList<CartItem>> ListItemsAsync(Guid cartId, CancellationToken cancellationToken = default) =>
        await LoadRelatedOrderedAsync<CartItem, Guid>(x => x.CartId == cartId, x => x.Id, false, false, cancellationToken);

    public void InsertItem(CartItem item) => AddRelated(item);

    public void RemoveItem(CartItem item) => RemoveRelated(item);

    public void RemoveItems(IEnumerable<CartItem> items) => RemoveRelatedRange(items);

    public async Task<IReadOnlyList<CartVolumeGiftChoice>> ListVolumeGiftChoicesAsync(
        Guid cartId,
        Guid vendorBranchId,
        CancellationToken cancellationToken = default) =>
        await LoadRelatedAsync<CartVolumeGiftChoice>(choice => choice.CartId == cartId && choice.VendorBranchId == vendorBranchId, cancellationToken);

    public void UpsertVolumeGiftChoice(CartVolumeGiftChoice choice)
    {
        CartVolumeGiftChoice? existing = FirstLocalOrPersistedRelated<CartVolumeGiftChoice>(row =>
            row.CartId == choice.CartId
            && row.VendorBranchId == choice.VendorBranchId
            && row.DiscountId == choice.DiscountId);
        if (existing is null)
        {
            AddRelated(choice);
            return;
        }

        existing.Replace(choice.TierId, choice.OptionId, choice.Waived, choice.ChosenAtUtc, choice.PurchaseFingerprint);
    }
}
