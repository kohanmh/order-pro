namespace OrderPro.Modules.DataImport.Infrastructure.Extract.Readers.ProductCategories;

internal sealed record EtlProductCategory(
    Guid Id,
    Guid PublicationBatchesGUID,
    Guid ProductId,
    Guid CategoryId,
    int DMLTypeID);
