namespace OrderPro.Modules.Pricing.Application.VendorBranches.Commands.ArchiveVendorBranch;

public sealed record ArchiveVendorBranchCommand(
    Guid Id,
    string RowVersion,
    string IdempotencyKey) : ICommand;
