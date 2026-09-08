using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Customers.Application.Countries.Queries.GetCountries;

public sealed record GetCountriesQuery() : IQuery<IReadOnlyList<CountryResponse>>;