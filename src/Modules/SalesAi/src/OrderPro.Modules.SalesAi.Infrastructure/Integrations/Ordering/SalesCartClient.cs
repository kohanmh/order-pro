using Microsoft.Extensions.DependencyInjection;
using OrderPro.Modules.Ordering.PublicApi;
using OrderPro.Modules.SalesAi.Application.Abstractions.Ordering;

namespace OrderPro.Modules.SalesAi.Infrastructure.Http;

internal sealed class SalesCartClient(IServiceScopeFactory scopes) : ISalesCartClient
{
    public async Task<bool> AddProductsAsync(
        Guid customerId,
        Guid storeId,
        IReadOnlyList<SalesCartLine> lines,
        string idempotencyKey,
        CancellationToken cancellationToken = default)
    {
        if (customerId == Guid.Empty || storeId == Guid.Empty || lines.Count == 0)
        {
            return false;
        }
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(8));
        try
        {
            // Keep the other module's persistence lifetime independent, as with the previous HTTP request.
            await using AsyncServiceScope scope = scopes.CreateAsyncScope();
            IOrderingOfferCartApi api = scope.ServiceProvider.GetRequiredService<IOrderingOfferCartApi>();
            return await api.AddOfferProductsAsync(customerId, storeId,
                [.. lines.Select(line => new OrderingCartProductLine(line.ProductId, line.Quantity))],
                idempotencyKey, timeout.Token);
        }
        catch (Exception) when (!cancellationToken.IsCancellationRequested)
        {
            return false;
        }
    }
}