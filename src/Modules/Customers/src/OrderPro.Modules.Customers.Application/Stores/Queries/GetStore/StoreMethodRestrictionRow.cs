using OrderPro.Modules.Customers.Domain.StoreCategories;
using OrderPro.Modules.Customers.Domain.Stores;
using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Customers.Application.Stores.Queries.GetStore;

internal sealed record StoreMethodRestrictionRow(
    StoreMethodScope Scope,
    Guid ScopeId,
    StoreMethodKind Kind,
    Guid MethodId);
