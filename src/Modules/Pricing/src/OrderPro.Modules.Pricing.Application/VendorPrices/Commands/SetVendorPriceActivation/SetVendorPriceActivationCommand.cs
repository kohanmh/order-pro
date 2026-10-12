using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Pricing.Application.VendorPrices.Commands.SetVendorPriceActivation;

public sealed record SetVendorPriceActivationCommand(
    Guid Id,
    bool IsActive,
    string RowVersion,
    string IdempotencyKey,
    Guid? ActorUserId = null) : ICommand;
