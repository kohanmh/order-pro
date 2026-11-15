namespace OrderPro.Modules.DataImport.Infrastructure.Apply.Categories;

internal sealed partial class CategoriesImportApplicator
{
    private sealed record StagedCategory(
        Guid Id,
        string Name,
        string SearchName,
        string Slug,
        Guid? ParentId,
        string ImagePath,
        int SortOrder,
        Guid? TaxRateId,
        bool IsActive,
        int DMLTypeID);
}
