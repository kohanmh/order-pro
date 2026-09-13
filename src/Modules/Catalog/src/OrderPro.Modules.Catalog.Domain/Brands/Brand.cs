using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Catalog.Domain.Brands;

public sealed class Brand : Entity
{
    private Brand() { }
    private Brand(Guid id, string name, string slug, DateTime now)
    {
        Id = id;
        Name = name;
        SearchName = name;
        Slug = slug;
        CreatedAtUtc = now;
    }
    public Guid Id { get; private set; }

    public string Name { get; private set; }
    public Guid TenantId { get; private set; }
    public byte[] RowVersion { get; private set; } = [];
    public string SearchName { get; private set; } = string.Empty;
    public string Slug { get; private set; } = string.Empty;
    public string LatinName { get; private set; } = string.Empty;
    public string ImagePath { get; private set; } = string.Empty;
    public int Priority { get; private set; }
    public bool IsActive { get; private set; } = true;
    public bool IsFavourite { get; private set; }
    public DateTime CreatedAtUtc { get; private set; }

    public static Brand Create(Guid id, string name, string slug, DateTime now)
    {
        return new Brand(id, name, slug, now);
    }

    public void Archive() => IsActive = false;
}