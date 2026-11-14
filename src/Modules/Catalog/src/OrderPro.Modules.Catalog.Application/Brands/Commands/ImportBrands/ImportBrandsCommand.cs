using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Catalog.Application.Brands.Commands.ImportBrands;

public sealed record ImportBrandsCommand(IReadOnlyList<ImportBrandItem> Items)
    : ICommand<ImportBrandsResult>;

public sealed record ImportBrandItem(
    Guid Id,
    int Action,
    string IdempotencyKey,
    string Name,
    string Slug,
    string? LatinName = null,
    string? ImagePath = null,
    int Priority = 0,
    bool IsActive = true,
    bool IsFavourite = false,
    string? OutSourceId = null);

public sealed record ImportBrandsResult(IReadOnlyList<ImportBrandItemResult> Results);

public sealed record ImportBrandItemResult(Guid Id, bool Succeeded, string? ErrorCode = null);

public static class ImportBrandActions
{
    public const int Upsert = 1;
    public const int Update = 2;
    public const int Archive = 3;
}
