using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Assistant.Application.Abstractions.Ordering;

public interface IAssistantOrderingClient
{
    Task<Result<string>> GetCartAsync(string bearer, Guid storeId, CancellationToken cancellationToken);

    Task<Result<string>> AddToCartAsync(
        string bearer,
        Guid storeId,
        Guid productId,
        decimal quantity,
        CancellationToken cancellationToken);

    Task<Result<string>> RemoveFromCartAsync(
        string bearer,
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
