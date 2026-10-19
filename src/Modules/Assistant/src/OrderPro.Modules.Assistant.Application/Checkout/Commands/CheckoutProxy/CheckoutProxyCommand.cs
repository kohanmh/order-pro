using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Assistant.Application.Checkout.Commands.CheckoutProxy;

public sealed record CheckoutProxyCommand(
    Guid CartId,
    Guid UserId,
    string Bearer,
    string BodyJson,
    bool Confirm) : ICommand<string>;
