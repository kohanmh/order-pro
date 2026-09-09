using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Customers.Application.Cities.Queries.GetCities;

public sealed record GetCitiesQuery(int CountryId) : IQuery<IReadOnlyList<CityResponse>>;
