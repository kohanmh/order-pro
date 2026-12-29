using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.SalesAi.Application.Offers.Commands.ApplyOfferToCart;

public sealed record ApplyOfferToCartCommand(
    Guid Id,
    Guid? StoreId,
    string? IdempotencyKey,
    Guid? ExpectedCustomerId = null,
    Guid? ExpectedUserId = null,
    bool VisitorSession = false) : ICommand;
