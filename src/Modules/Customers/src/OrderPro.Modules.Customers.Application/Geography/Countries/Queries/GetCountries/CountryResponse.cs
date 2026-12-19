namespace OrderPro.Modules.Customers.Application.Geography.Countries.Queries.GetCountries;

public sealed class CountryResponse
{
    public int Id { get; init; }
    public string Name { get; init; } = default!;
    public string Code { get; init; } = default!;
    public bool IsActive { get; init; }
}