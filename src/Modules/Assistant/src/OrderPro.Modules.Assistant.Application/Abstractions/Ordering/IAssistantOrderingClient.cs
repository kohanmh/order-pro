using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Assistant.Application.Abstractions.Ordering;

public interface IAssistantOrderingClient
{
    Task<Result<string>> GetCartAsync(
        string bearer,
        Guid customerId,
        Guid storeId,
        CancellationToken cancellationToken);

    Task<Result<string>> AddProductsAsync(
        string bearer,
        Guid customerId,
        Guid storeId,
        IReadOnlyList<(Guid ProductId, int Quantity)> lines,
        string idempotencyKey,
        CancellationToken cancellationToken,
        bool allowPartialStockFailures = false);

    Task<Result<string>> RemoveFromCartAsync(
        string bearer,
        Guid customerId,
        Guid storeId,
        Guid productId,
        CancellationToken cancellationToken);

    Task<Result<string>> GetRecentOrdersAsync(
        string bearer,
        Guid customerId,
        Guid storeId,
        int limit,
        CancellationToken cancellationToken);
}
