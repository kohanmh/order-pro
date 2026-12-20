namespace OrderPro.Modules.Customers.Application.Customers.Queries.Access;

internal sealed record EnsureCurrentPricingScopeQuery(Guid UserId, Guid? CustomerId, Guid? StoreId) : IQuery<bool>;
