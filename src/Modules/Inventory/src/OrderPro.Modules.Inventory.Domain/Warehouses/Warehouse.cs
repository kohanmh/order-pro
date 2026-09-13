using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Inventory.Domain.Warehouses;

public sealed class Warehouse : Entity
{
    private Warehouse() { }
    private Warehouse(Guid id, string name, string code)
    {
        Id = id;
        Name = name;
        Code = code;
    }
    public Guid Id { get; private set; }
    public Guid TenantId { get; private set; }
    public string Name { get; private set; }
    public string Code { get; private set; }
    public bool IsActive { get; private set; }

    public static Warehouse Create(string name, string code) =>
        new(Guid.NewGuid(), name, code);

    public void Update(string name, string code)
    {
        Name = name;
        Code = code;
    }
    public void Archive() => IsActive = false;
}