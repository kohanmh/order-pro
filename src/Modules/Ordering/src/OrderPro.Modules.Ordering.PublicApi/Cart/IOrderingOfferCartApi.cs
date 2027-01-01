namespace OrderPro.Modules.Ordering.PublicApi;

/// <summary>Apply offer lines as the current authorized cart caller, preserving the original cart command.</summary>
public interface IOrderingOfferCartApi
{
    Task<bool> AddOfferProductsAsync(Guid customerId, Guid storeId, IReadOnlyList<OrderingCartProductLine> lines,
        string idempotencyKey, CancellationToken cancellationToken = default);
}