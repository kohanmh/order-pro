using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Assistant.Application.Abstractions.Catalog;

public sealed record AssistantProductHit(
    Guid ProductId,
    string Name,
    string? Brand,
    decimal? Price,
    bool InStock,
    Guid? VendorProductId = null,
    string? Currency = null,
    string? SkipReason = null,
    bool? IsActive = null,
    string? Barcode = null,
    decimal? VendorPrice = null,
    decimal? DiscountPercent = null,
    decimal? TaxPercent = null);

public interface IAssistantCatalogClient
{
    Task<Result<IReadOnlyList<AssistantProductHit>>> SearchAsync(
        string bearer,
        Guid customerId,
        Guid storeId,
        string query,
        int limit,
        CancellationToken cancellationToken);

    Task<Result<IReadOnlyDictionary<Guid, AssistantProductPackaging>>> GetPackagingAsync(
        string bearer,
        Guid customerId,
        Guid storeId,
        IReadOnlyList<Guid> productIds,
        CancellationToken cancellationToken);
}
