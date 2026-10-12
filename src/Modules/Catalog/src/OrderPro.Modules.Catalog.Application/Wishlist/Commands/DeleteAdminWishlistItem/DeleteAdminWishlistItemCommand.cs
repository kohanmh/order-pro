using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Catalog.Application.Wishlist.Commands.DeleteAdminWishlistItem;

public sealed record DeleteAdminWishlistItemCommand(Guid Id) : ICommand;
