using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Customers.Domain.Provinces;

namespace OrderPro.Modules.Customers.Domain.Countries;

public sealed class Country : Entity
{
    private readonly List<Province> _provinces = [];

    private Country()
    {
    }

    private Country(string name, string code)
    {
        Name = name;
        Code = code;
        IsActive = true;
    }

    public int Id { get; private set; }
    public string Name { get; private set; } = null!;
    public string Code { get; private set; } = null!;
    public bool IsActive { get; private set; }
    public byte[] RowVersion { get; private set; } = [];

    public IReadOnlyCollection<Province> Provinces => _provinces.AsReadOnly();

    public static Country Create(string name, string code)
    {
        return new Country(name.Trim(), code.Trim().ToUpperInvariant());
    }

    public void Update(string name, string code)
    {
        if (name != Name)
        {
            Name = name;
        }

        if (code != Code)
        {
            Code = code;
        }
    }

    public void SetActive(bool isActive)
    {
        IsActive = isActive;
    }
}
