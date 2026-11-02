using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Ordering.Application.Abstractions.Catalog;

public sealed record CatalogDiscountFacts(
    Guid ProductId,
    string ProductName,
    string ProductSku,
    string Unit,
    int MinOrderQuantity,
    int MaxOrderQuantity,
    int PackSize,
    int PiecesPerCarton,
    decimal TaxPercent,
    IReadOnlyList<Guid> CategoryIds,
    IReadOnlyList<Guid>? AllowedPaymentMethodIds,
    IReadOnlyList<Guid>? AllowedDeliveryMethodIds);

public interface ICatalogRuleClient
{
    Task<Result<IReadOnlyDictionary<Guid, CatalogDiscountFacts>>> GetManyAsync(
        IReadOnlyList<Guid> productIds,
        Guid customerId,
        Guid? storeId,
        string bearer,
        CancellationToken cancellationToken);

    Task<Result<CatalogDiscountFacts>> GetAsync(
        Guid productId,
        Guid customerId,
        Guid? storeId,
        string bearer,
        CancellationToken cancellationToken);
}
