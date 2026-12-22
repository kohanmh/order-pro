using OrderPro.Modules.Customers.Domain.Stores;

namespace OrderPro.Modules.Customers.Application.Customers.Queries.GetDiscountAudience;

internal sealed record DiscountRestrictionRow(StoreMethodScope Scope, Guid ScopeId, StoreMethodKind Kind, Guid MethodId);
