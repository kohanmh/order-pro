namespace OrderPro.Modules.Pricing.Application.VendorBranches.Commands.SaveBranchCoverage;

public interface IBranchCoverageWriter
{
    Task<Result> SaveAsync(Guid branchId, Guid actor, string vertices, string wkt, bool publish, CancellationToken cancellationToken);
}
