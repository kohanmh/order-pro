using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Pricing.Application.VendorPrices.Commands.ArchiveVendorPrice;

public sealed record ArchiveVendorPriceCommand(
    Guid Id,
    string RowVersion,
    string IdempotencyKey) : ICommand;
