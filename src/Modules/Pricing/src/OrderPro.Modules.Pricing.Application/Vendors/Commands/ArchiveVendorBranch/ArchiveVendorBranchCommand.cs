using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Pricing.Application.Vendors.Commands.ArchiveVendorBranch;

public sealed record ArchiveVendorBranchCommand(
    Guid Id,
    string RowVersion,
    string IdempotencyKey) : ICommand;
