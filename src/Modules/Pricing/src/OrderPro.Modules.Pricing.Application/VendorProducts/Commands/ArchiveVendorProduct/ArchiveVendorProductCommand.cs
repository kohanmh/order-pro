using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Pricing.Application.VendorProducts.Commands.ArchiveVendorProduct;

public sealed record ArchiveVendorProductCommand(
    Guid Id,
    string RowVersion,
    string IdempotencyKey) : ICommand;
