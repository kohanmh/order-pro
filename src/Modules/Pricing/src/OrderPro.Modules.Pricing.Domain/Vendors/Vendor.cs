using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Pricing.Domain.Vendors;

public sealed class Vendor : Entity
{
    private Vendor() { }
    private Vendor(Guid id, string name, string code, DateTime now)
    {
        Id = id;
        Name = name;
        Code = code;
        CreatedAtUtc = now;
    }
    public Guid Id { get; private set; }
    public string Name { get; private set; }
    public string Code { get; private set; }
    public string Phone { get; private set; }
    public string Address { get; private set; }
    public string EconomicCode { get; private set; }
    public string ImagePath { get; private set; }
    public bool IsActive { get; private set; } = true;
    public DateTime CreatedAtUtc { get; private set; }
    public byte[] RowVersion { get; private set; } = [];

    public static Vendor Create(string name, string code, DateTime now)
    {
        return new Vendor(Guid.NewGuid(), name, code, now);
    }
}