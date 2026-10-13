using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Assistant.Application.Abstractions.Catalog;

public sealed record AssistantProductHit(
    Guid ProductId,
    string Name,
    string? Brand,
    decimal? Price,
    bool InStock);

public interface IAssistantCatalogClient
{
    Task<Result<IReadOnlyList<AssistantProductHit>>> SearchAsync(
        string bearer,
        Guid customerId,
        Guid storeId,
        string query,
        int limit,
        CancellationToken cancellationToken);
}
