using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Ordering.Domain;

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
    /// <summary>
    /// Bulk lightweight category-scope check for optional suggestion
    /// candidates. Default fails closed so unimplemented clients never
    /// silently treat candidates as permitted.
    /// </summary>
    Task<Result<IReadOnlyList<Guid>>> GetPermittedProductIdsAsync(
        IReadOnlyList<Guid> productIds,
        string bearer,
        CancellationToken cancellationToken) =>
        Task.FromResult(Result.Failure<IReadOnlyList<Guid>>(OrderingErrors.CatalogFactsFailed));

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
