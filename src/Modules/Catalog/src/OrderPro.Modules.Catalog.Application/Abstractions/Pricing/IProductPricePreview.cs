using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Catalog.Application.Abstractions.Pricing;

public sealed record CatalogPricePreviewItem(
    Guid ProductId,
    decimal UnitPrice,
    int Quantity,
    int PiecesPerCarton,
    IReadOnlyList<Guid> CategoryIds);

public sealed record CatalogPricePreviewResult(
    Guid ProductId,
    bool HasDiscount,
    decimal FinalUnitPrice,
    decimal DiscountPercent);

public interface IProductPricePreview
{
    Task<Result<IReadOnlyList<CatalogPricePreviewResult>>> PreviewManyAsync(
        IReadOnlyList<CatalogPricePreviewItem> items,
        Guid? customerId,
        IReadOnlyList<Guid> customerCategoryIds,
        IReadOnlyList<Guid> storeCategoryIds,
        CancellationToken cancellationToken);
}

public sealed class CatalogEngagementOptions
{
    public const string SectionName = "Catalog:Engagement";

    public string BaseUrl { get; init; } = string.Empty;
    public string InternalApiKey { get; init; } = string.Empty;
}
