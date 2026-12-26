using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Customers.Application.Stores.Queries.GetIntelligenceStores;

public sealed record GetIntelligenceStoresQuery(Guid? CustomerId, string SearchTerm = "") : IQuery<IReadOnlyList<IntelligenceStoreResponse>>;

public sealed record GetIntelligenceStoreQuery(Guid StoreId) : IQuery<IntelligenceStoreResponse>;

public sealed record IntelligenceStoreResponse(
    Guid Id,
    Guid CustomerId,
    string Code,
    string Name,
    int? CityId,
    bool IsActive);
