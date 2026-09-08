namespace OrderPro.Modules.Customers.Domain.Customers;

public sealed class Province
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
    public int Id { get; private set; }
    public int CountryId { get; private set; }
    public string Name { get; private set; } = null!;
    public string Code { get; private set; }
    public bool IsActive { get; private set; }
    public byte[] RowVersion { get; private set; }

    public Country Country { get; private set; } = null!;
    public IReadOnlyCollection<City> Cities => _cities.AsReadOnly();

    public static Province Create(int countryId, string name, string code)
    {
        return new Province(countryId, name.Trim(), code.Trim().ToUpperInvariant());
    }
    public void Update(int countryId, string name)
    {
        if (name != Name)
        {
            Name = name;
        }
        if (countryId != CountryId)
        {
            CountryId = countryId;
        }
    }
}