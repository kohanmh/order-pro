namespace OrderPro.Modules.DataImport.Infrastructure.Extract.Readers.VendorPrices;

internal sealed record EtlVendorPrice(
    Guid Id,
    Guid? PublicationBatchesGUID,
    Guid VendorProductId,
    Guid? CustomerId,
    Guid? StoreId,
    int MinimumQuantity,
    decimal Price,
    decimal UnitCost,
    DateTime ValidFromUtc,
    DateTime? ValidUntilUtc,
    bool IsActive,
    DateTime CreatedAtUtc,
    byte[] RowVersion,
    Guid? CreatedByUserId,
    int? DMLTypeID);
