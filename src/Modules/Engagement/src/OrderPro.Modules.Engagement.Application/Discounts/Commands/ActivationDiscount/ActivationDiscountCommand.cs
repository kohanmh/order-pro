using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Engagement.Application.Discounts.Commands.ActivationDiscount;

public sealed record ActivationDiscountCommand(
    Guid Id,
    bool IsActive,
    string RowVersion,
    string IdempotencyKey) : ICommand;
