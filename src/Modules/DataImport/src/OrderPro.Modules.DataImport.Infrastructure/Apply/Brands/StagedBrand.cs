namespace OrderPro.Modules.DataImport.Infrastructure.Apply.Brands;

internal sealed partial class BrandsImportApplicator
{
    private sealed record StagedBrand(
        Guid Id,
        string Name,
        string SearchName,
        string Slug,
        string LatinName,
        string ImagePath,
        int Priority,
        bool IsActive,
        bool IsFavourite,
        string? OutSourceID,
        int DMLTypeID);
}
