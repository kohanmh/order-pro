namespace OrderPro.Modules.Customers.Application.Stores.Checkout;

internal interface IActiveStoreCheckoutLease
{
    Task<Result<T>> ExecuteAsync<T>(
        Guid customerId, Guid storeId, Func<CancellationToken, Task<Result<T>>> action,
        CancellationToken cancellationToken);
}
