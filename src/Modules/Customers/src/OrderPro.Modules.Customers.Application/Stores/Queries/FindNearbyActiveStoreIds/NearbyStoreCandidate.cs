namespace OrderPro.Modules.Customers.Application.Stores.Queries.FindNearbyActiveStoreIds;

internal sealed record NearbyStoreCandidate(Guid Id, decimal Latitude, decimal Longitude);
