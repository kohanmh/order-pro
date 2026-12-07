using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Catalog.Application.Abstractions.Pricing;

public sealed record CatalogPricePreviewItem(
    Guid ProductId,
    decimal UnitPrice,
    int Quantity,
    int PiecesPerCarton,
    IReadOnlyList<Guid> CategoryIds,
    Guid? VendorId = null);

public sealed record CatalogPricePreviewResult(
    Guid ProductId,
    bool HasDiscount,
    decimal FinalUnitPrice,
    decimal DiscountPercent,
    decimal MaxMarginPercent = 0,
    bool HasTimedDiscount = false);

public interface IProductPricePreview
{
    Task<Result<IReadOnlyList<CatalogPricePreviewResult>>> PreviewManyAsync(
        IReadOnlyList<CatalogPricePreviewItem> items,
        Guid? customerId,
        IReadOnlyList<Guid> customerCategoryIds,
        IReadOnlyList<Guid> storeCategoryIds,
        Guid? vendorId,
        CancellationToken cancellationToken);
}

public sealed class CatalogEngagementOptions
{
    public const string SectionName = "Catalog:Engagement";

    public string BaseUrl { get; init; } = string.Empty;
    public string InternalApiKey { get; init; } = string.Empty;
}
