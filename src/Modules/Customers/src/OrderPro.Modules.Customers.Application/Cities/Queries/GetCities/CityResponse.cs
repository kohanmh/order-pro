namespace OrderPro.Modules.Customers.Application.Cities.Queries.GetCities;

public sealed class CityResponse
{
    public int Id { get; init; }
    public string Name { get; init; } = default!;
    public ProvinceResponse Province { get; init; } = default!;
}
public sealed class ProvinceResponse
{
    public int Id { get; init; }
    public string Name { get; init; } = default!;
}
