namespace OrderPro.Modules.Customers.Domain.Customers;

public sealed class Country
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
    public string Name { get; set; }
    public string Code { get; set; }
    public bool IsActive { get; set; }
    public byte[] RowVersion { get; set; }

    public IReadOnlyCollection<Province> Provinces => _provinces.AsReadOnly();

    public static Country Create(string name, string code)
    {
        return new Country(name.Trim(), code.Trim().ToUpperInvariant());
    }
}