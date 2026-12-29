namespace OrderPro.Modules.Customers.Application.Stores.Queries.GetIntelligenceStores;

public sealed record GetIntelligenceStoresQuery(Guid? CustomerId, string SearchTerm = "") : IQuery<IReadOnlyList<IntelligenceStoreResponse>>
{
    public Guid? CallerId { get; init; }
}

public sealed record GetIntelligenceStoreQuery(Guid StoreId) : IQuery<IntelligenceStoreResponse>
{
    public Guid? CallerId { get; init; }
}

public sealed record IntelligenceStoreResponse(
    Guid Id,
    Guid CustomerId,
    string Code,
    string Name,
    int? CityId,
    bool IsActive);
