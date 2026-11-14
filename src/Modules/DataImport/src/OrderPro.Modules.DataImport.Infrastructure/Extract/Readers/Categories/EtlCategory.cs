namespace OrderPro.Modules.DataImport.Infrastructure.Extract.Readers.Categories;

internal sealed record EtlCategory(
    Guid Id,
    Guid PublicationBatchesGUID,
    string Name,
    string SearchName,
    string Slug,
    Guid? ParentId,
    string ImagePath,
    int SortOrder,
    Guid? TaxRateId,
    bool IsActive,
    DateTime CreatedAtUtc,
    byte[] RowVersion,
    int DMLTypeID);
