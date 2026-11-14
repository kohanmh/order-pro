using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Catalog.Application.Products.Commands.ImportProductCategories;

public sealed record ImportProductCategoriesCommand(IReadOnlyList<ImportProductCategoryItem> Items)
    : ICommand<ImportProductCategoriesResult>;

public sealed record ImportProductCategoryItem(
    Guid Id,
    int Action,
    string IdempotencyKey,
    Guid ProductId,
    Guid CategoryId);

public sealed record ImportProductCategoriesResult(IReadOnlyList<ImportProductCategoryItemResult> Results);

public sealed record ImportProductCategoryItemResult(Guid Id, bool Succeeded, string? ErrorCode = null);

public static class ImportProductCategoryActions
{
    public const int Upsert = 1;
    public const int Update = 2;
    public const int Archive = 3;
}
