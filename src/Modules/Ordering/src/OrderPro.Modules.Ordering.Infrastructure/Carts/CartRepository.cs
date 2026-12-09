using OrderPro.Modules.Ordering.Domain.Carts;
using OrderPro.Modules.Ordering.Domain.Carts.CartItems;
using OrderPro.Modules.Ordering.Domain.Carts.CartVolumeGiftChoices;
using Microsoft.EntityFrameworkCore;
using OrderPro.Modules.Ordering.Infrastructure.Database;

namespace OrderPro.Modules.Ordering.Infrastructure.Carts;

internal sealed class CartRepository(OrderingDbContext context) : ICartRepository
{
    public Task<Cart?> GetAsync(Guid id, CancellationToken cancellationToken = default) =>
        context.Carts.Include(x => x.Items).FirstOrDefaultAsync(x => x.Id == id, cancellationToken);

    public Task<Cart?> GetOwnedAsync(Guid userId, Guid id, CancellationToken cancellationToken = default) =>
        context.Carts.Include(x => x.Items).FirstOrDefaultAsync(x => x.Id == id && x.UserId == userId, cancellationToken);

    public Task<Cart?> GetByOwnerScopeAsync(
        Guid userId,
        Guid customerId,
        Guid? storeId,
        CancellationToken cancellationToken = default) =>
        context.Carts.Include(x => x.Items).FirstOrDefaultAsync(
            x => x.UserId == userId && x.CustomerId == customerId && x.StoreId == storeId,
            cancellationToken);

    public async Task<IReadOnlyList<Cart>> ListOwnedAsync(Guid userId, CancellationToken cancellationToken = default) =>
        await context.Carts
            .Include(x => x.Items)
            .Where(x => x.UserId == userId)
            .OrderByDescending(x => x.UpdatedAtUtc)
            .ToListAsync(cancellationToken);

    public Task<CartItem?> GetItemAsync(Guid cartId, Guid itemId, CancellationToken cancellationToken = default) =>
        context.CartItems.FirstOrDefaultAsync(x => x.CartId == cartId && x.Id == itemId, cancellationToken);

    public Task<CartItem?> GetItemByOfferAsync(
        Guid cartId,
        Guid productId,
        Guid? vendorBranchId,
        CancellationToken cancellationToken = default) =>
        context.CartItems.FirstOrDefaultAsync(
            x => x.CartId == cartId && x.ProductId == productId && x.VendorBranchId == vendorBranchId,
            cancellationToken);

    public Task<CartItem?> GetItemByVendorProductAsync(
        Guid cartId,
        Guid vendorProductId,
        CancellationToken cancellationToken = default) =>
        context.CartItems.FirstOrDefaultAsync(
            x => x.CartId == cartId && x.VendorProductId == vendorProductId,
            cancellationToken);

    public async Task<IReadOnlyList<CartItem>> ListItemsAsync(Guid cartId, CancellationToken cancellationToken = default) =>
        await context.CartItems.AsNoTracking()
            .Where(x => x.CartId == cartId)
            .OrderBy(x => x.Id)
            .ToListAsync(cancellationToken);

    public void Insert(Cart cart) => context.Carts.Add(cart);

    public void InsertItem(CartItem item) => context.CartItems.Add(item);

    public void RemoveItem(CartItem item) => context.CartItems.Remove(item);

    public void RemoveItems(IEnumerable<CartItem> items) => context.CartItems.RemoveRange(items);

    public async Task<IReadOnlyList<CartVolumeGiftChoice>> ListVolumeGiftChoicesAsync(
        Guid cartId,
        Guid vendorBranchId,
        CancellationToken cancellationToken = default) =>
        await context.CartVolumeGiftChoices
            .Where(choice => choice.CartId == cartId && choice.VendorBranchId == vendorBranchId)
            .ToListAsync(cancellationToken);

    public void UpsertVolumeGiftChoice(CartVolumeGiftChoice choice)
    {
        CartVolumeGiftChoice? existing = context.CartVolumeGiftChoices.Local.FirstOrDefault(row =>
            row.CartId == choice.CartId
            && row.VendorBranchId == choice.VendorBranchId
            && row.DiscountId == choice.DiscountId);
        existing ??= context.CartVolumeGiftChoices.FirstOrDefault(row =>
            row.CartId == choice.CartId
            && row.VendorBranchId == choice.VendorBranchId
            && row.DiscountId == choice.DiscountId);
        if (existing is null)
        {
            context.CartVolumeGiftChoices.Add(choice);
            return;
        }

        existing.Replace(choice.TierId, choice.OptionId, choice.Waived, choice.ChosenAtUtc, choice.PurchaseFingerprint);
    }
}
