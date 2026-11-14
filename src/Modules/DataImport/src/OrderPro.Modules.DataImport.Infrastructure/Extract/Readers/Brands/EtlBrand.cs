namespace OrderPro.Modules.DataImport.Infrastructure.Extract.Readers.Brands;

internal sealed record EtlBrand(
    Guid Id,
    Guid PublicationBatchesGUID,
    string Name,
    string SearchName,
    string Slug,
    string LatinName,
    string ImagePath,
    int Priority,
    bool IsActive,
    bool IsFavourite,
    DateTime CreatedAtUtc,
    byte[] RowVersion,
    string? OutSourceID,
    int DMLTypeID);
