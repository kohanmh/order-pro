namespace OrderPro.Modules.Customers.Application.Stores.Queries.SuggestStoreAddress;

public sealed record SuggestStoreAddressQuery(decimal Latitude, decimal Longitude) : IQuery<string>;
