namespace OrderPro.Modules.Customers.Application.Customers.Queries.Access;

internal sealed record CheckStoreAccessQuery(Guid UserId, Guid CustomerId, Guid StoreId) : IQuery<bool>;
