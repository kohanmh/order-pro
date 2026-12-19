namespace OrderPro.Modules.Customers.Application.Geography.Provinces.Queries.GetProvinces;

public sealed class ProvinceResponse
{
    public int Id { get; init; }
    public string Name { get; init; } = default!;
    public string Code { get; init; } = default!;
    public CountryResponse Country { get; set; } = default!;
}
public sealed class CountryResponse
{
    public int Id { get; init; }
    public string Name { get; init; } = default!;
}