using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Customers.Application.Stores.Checkout;

namespace OrderPro.Modules.Customers.Infrastructure.Stores;

internal sealed class CheckoutStoreLease(IReadTransactionExecutor<CustomersQueryModule> executor) : IActiveStoreCheckoutLease
{
    internal const string EligibilitySql = """
        SELECT [IsActive] FROM [customers].[Stores] WITH (HOLDLOCK, ROWLOCK)
        WHERE [Id] = @storeId AND [CustomerId] = @customerId;
        """;

    public Task<Result<T>> ExecuteAsync<T>(
        Guid customerId, Guid storeId, Func<CancellationToken, Task<Result<T>>> action,
        CancellationToken cancellationToken) =>
        executor.ExecuteAsync<bool, Result<T>>(new { storeId, customerId }, (active, token) => active
            ? action(token)
            : Task.FromResult(Result.Failure<T>(Error.Conflict("Stores.Inactive", "این فروشگاه برای سفارش جدید فعال نیست."))),
            cancellationToken);
}
