namespace OrderPro.Modules.Pricing.Application.VendorBranches.Commands.SaveBranchCoverage;

public sealed record SaveBranchCoverageCommand(Guid BranchId, Guid Actor, IReadOnlyList<CoverageVertex> Vertices, bool Publish) : ICommand;
