using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Engagement.Application.Discounts.Commands.ArchiveDiscount;

public sealed record ArchiveDiscountCommand(
    Guid Id,
    string RowVersion,
    string IdempotencyKey) : ICommand;
