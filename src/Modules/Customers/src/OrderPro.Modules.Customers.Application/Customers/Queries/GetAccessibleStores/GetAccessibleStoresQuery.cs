using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Customers.Application.Customers.Queries.GetAccessibleStores;

public sealed record GetAccessibleStoresQuery(Guid UserId, Guid CustomerId, Guid? DelegatedStoreId = null)
    : IQuery<IReadOnlyList<AccessibleStoreResponse>>;

public sealed record AccessibleStoreResponse(
    Guid Id,
    string Name,
    string Code,
    string Phone,
    string Address,
    string PostalCode);
