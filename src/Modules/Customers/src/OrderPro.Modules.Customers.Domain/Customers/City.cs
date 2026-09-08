using OrderPro.Modules.Customers.Domain.Provinces;

namespace OrderPro.Modules.Customers.Domain.Customers;

public sealed class City
{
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
    public byte[] RowVersion { get; private set; }

    public Province Province { get; private set; } = null!;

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
}
