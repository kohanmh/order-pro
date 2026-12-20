namespace OrderPro.Modules.Customers.Application.Customers.Queries.Access;

internal sealed record ValidateActiveResourceScopeQuery(Guid CustomerId, Guid? StoreId) : IQuery<bool>;
