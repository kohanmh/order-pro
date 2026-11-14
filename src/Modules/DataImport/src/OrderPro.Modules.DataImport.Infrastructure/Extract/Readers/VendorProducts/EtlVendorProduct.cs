namespace OrderPro.Modules.DataImport.Infrastructure.Extract.Readers.VendorProducts;

internal sealed record EtlVendorProduct(
    Guid Id,
    Guid PublicationBatchesGUID,
    Guid VendorBranchId,
    Guid ProductId,
    string VendorSku,
    int MinimumQuantity,
    bool IsActive,
    DateTime CreatedAtUtc,
    DateTime UpdatedAtUtc,
    byte[] RowVersion,
    int DMLTypeID);
