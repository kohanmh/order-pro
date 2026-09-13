using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Customers.Domain.Provinces;
using OrderPro.Modules.Customers.Domain.Stores;

namespace OrderPro.Modules.Customers.Domain.Cities;

public sealed class City : Entity
{
    private readonly List<Store> _stores = [];

    private City()
    {
    }

    private City(int provinceId, string name)
    {
        ProvinceId = provinceId;
        Name = name;
        IsActive = true;
    }

    public int Id { get; private set; }
    public int ProvinceId { get; private set; }
    public string Name { get; private set; } = null!;
    public bool IsActive { get; private set; }
    public byte[] RowVersion { get; private set; } = [];

    public Province Province { get; private set; } = null!;
    public IReadOnlyCollection<Store> Stores => _stores.AsReadOnly();

    public static City Create(int provinceId, string name)
    {
        return new City(provinceId, name.Trim());
    }

    public void Update(int provinceId, string name)
    {
        if (name != Name)
        {
            Name = name;
        }

        if (provinceId != ProvinceId)
        {
            ProvinceId = provinceId;
        }
    }

    public void SetActive(bool isActive)
    {
        IsActive = isActive;
    }
}
