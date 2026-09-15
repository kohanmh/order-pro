using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Pricing.Application.Vendors.Commands.ArchiveVendor;

public sealed record ArchiveVendorCommand(
    Guid Id,
    string RowVersion,
    string IdempotencyKey) : ICommand;
