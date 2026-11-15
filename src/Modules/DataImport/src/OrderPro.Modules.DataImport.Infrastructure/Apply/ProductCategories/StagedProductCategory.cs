namespace OrderPro.Modules.DataImport.Infrastructure.Apply.ProductCategories;

internal sealed partial class ProductCategoriesImportApplicator
{
    private sealed record StagedProductCategory(
        Guid Id,
        Guid ProductId,
        Guid CategoryId,
        int DMLTypeID);
}
