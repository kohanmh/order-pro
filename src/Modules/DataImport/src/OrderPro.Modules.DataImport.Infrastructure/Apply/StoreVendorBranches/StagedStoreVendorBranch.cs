namespace OrderPro.Modules.DataImport.Infrastructure.Apply.StoreVendorBranches;

internal sealed partial class StoreVendorBranchesImportApplicator
{
    private sealed record StagedStoreVendorBranch(
        Guid Id,
        Guid StoreId,
        Guid VendorId,
        Guid VendorBranchId,
        int DMLTypeID);
}
