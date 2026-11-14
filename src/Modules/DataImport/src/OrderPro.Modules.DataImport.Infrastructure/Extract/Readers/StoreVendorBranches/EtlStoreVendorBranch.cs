namespace OrderPro.Modules.DataImport.Infrastructure.Extract.Readers.StoreVendorBranches;

internal sealed record EtlStoreVendorBranch(
    Guid Id,
    Guid PublicationBatchesGUID,
    Guid StoreId,
    Guid VendorId,
    Guid VendorBranchId,
    int DMLTypeID);
