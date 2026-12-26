using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Customers.Application.Customers.Queries.GetAccessibleStores;

public sealed record GetAccessibleStoresQuery(Guid UserId, Guid CustomerId, Guid? DelegatedStoreId = null, string SearchTerm = "")
    : IQuery<IReadOnlyList<AccessibleStoreResponse>>;
