namespace OrderPro.Modules.Customers.Application.Stores.Queries.FindNearbyActiveStoreIds;

public sealed record FindNearbyActiveStoreIdsQuery(
    Guid OriginStoreId,
    double RadiusKilometers,
    int MaxCandidates) : IQuery<IReadOnlyList<Guid>>;
