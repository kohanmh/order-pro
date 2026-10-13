namespace OrderPro.Modules.SalesAi.Application.Abstractions.Ordering;

public sealed record SalesCartLine(Guid ProductId, int Quantity);

public interface ISalesCartClient
{
    Task<bool> AddProductsAsync(
        Guid customerId,
        Guid storeId,
        IReadOnlyList<SalesCartLine> lines,
        string idempotencyKey,
        CancellationToken cancellationToken = default);
}
