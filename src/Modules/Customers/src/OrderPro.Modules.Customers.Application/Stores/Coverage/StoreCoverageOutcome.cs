namespace OrderPro.Modules.Customers.Application.Stores.Coverage;

public sealed record StoreCoverageOutcome(
    Guid VendorId,
    string VendorName,
    string Status,
    Guid? BranchId,
    string? BranchName);
