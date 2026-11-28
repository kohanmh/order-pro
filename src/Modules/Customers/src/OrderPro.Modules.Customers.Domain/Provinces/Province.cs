using OrderPro.Modules.Customers.Domain.Countries;
using OrderPro.Modules.Customers.Domain.Provinces.Cities;
using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Customers.Domain.Provinces;

public sealed class Province : AggregateRoot<int>
{
    private readonly List<City> _cities = [];

    private Province()
    {
    }

    private Province(int countryId, string name, string code)
    {
        CountryId = countryId;
        Name = name;
        Code = code;
        IsActive = true;
    }

    public int CountryId { get; private set; }
    public string Name { get; private set; } = null!;
    public string Code { get; private set; } = null!;
    public bool IsActive { get; private set; }
    public byte[] RowVersion { get; private set; } = [];

    public Country Country { get; private set; } = null!;
    public IReadOnlyCollection<City> Cities => _cities.AsReadOnly();

    public static Province Create(int countryId, string name, string code)
    {
        return new Province(countryId, name.Trim(), code.Trim().ToUpperInvariant());
    }

    public void Update(int countryId, string name, string code)
    {
        if (name != Name)
        {
            Name = name;
        }

        if (code != Code)
        {
            Code = code;
        }

        if (countryId != CountryId)
        {
            CountryId = countryId;
        }
    }

    public void SetActive(bool isActive)
    {
        IsActive = isActive;
    }
}
