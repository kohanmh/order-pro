using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Catalog.Application.Categories.Commands.ImportCategories;

public sealed record ImportCategoriesCommand(IReadOnlyList<ImportCategoryItem> Items)
    : ICommand<ImportCategoriesResult>;

public sealed record ImportCategoryItem(
    Guid Id,
    int Action,
    string IdempotencyKey,
    string Name,
    string Slug,
    Guid? ParentId = null,
    string? ImagePath = null,
    int SortOrder = 0,
    Guid? TaxRateId = null,
    bool IsActive = true);

public sealed record ImportCategoriesResult(IReadOnlyList<ImportCategoryItemResult> Results);

public sealed record ImportCategoryItemResult(Guid Id, bool Succeeded, string? ErrorCode = null);

public static class ImportCategoryActions
{
    public const int Upsert = 1;
    public const int Update = 2;
    public const int Archive = 3;
}
