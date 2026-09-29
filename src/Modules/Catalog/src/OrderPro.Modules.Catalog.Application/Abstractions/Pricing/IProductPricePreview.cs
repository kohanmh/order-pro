using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Catalog.Application.Abstractions.Pricing;

public sealed record CatalogPricePreview(bool HasDiscount, decimal FinalUnitPrice);

public interface IProductPricePreview
{
    Task<Result<CatalogPricePreview>> PreviewAsync(
        Guid productId,
        decimal unitPrice,
        int quantity,
        int piecesPerCarton,
        IReadOnlyList<Guid> categoryIds,
        Guid? customerId,
        CancellationToken cancellationToken);
}

public sealed class CatalogEngagementOptions
{
    public const string SectionName = "Catalog:Engagement";

    public string BaseUrl { get; init; } = string.Empty;
    public string InternalApiKey { get; init; } = string.Empty;
}
