using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Customers.Application.Customers.Queries.CanAccessFinancialScope;

public sealed record CanAccessFinancialScopeQuery(Guid UserId, Guid CustomerId) : IQuery<bool>;
