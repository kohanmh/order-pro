using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Customers.Domain.Customers;

namespace OrderPro.Modules.Customers.Domain.StoreCategories;

public sealed class StoreCategory : Entity
{
    private readonly List<StoreCategoryMembership> _memberships = [];

    private StoreCategory()
    {
    }

    public Guid Id { get; private set; }
    public string Name { get; private set; } = null!;
    public decimal DiscountPercent { get; private set; }
    public bool IsDefault { get; private set; }
    public int SortOrder { get; private set; }
    public DateTime CreatedAt { get; private set; }
    public DateTime UpdatedAt { get; private set; }
    public byte[] RowVersion { get; private set; } = null!;

    public IReadOnlyCollection<StoreCategoryMembership> Memberships => _memberships.AsReadOnly();

    public static StoreCategory Create(
        string name,
        decimal discountPercent,
        bool isDefault,
        int sortOrder = 0)
    {
        DateTime now = DateTime.UtcNow;

        return new StoreCategory
        {
            Id = Guid.NewGuid(),
            Name = name.Trim(),
            DiscountPercent = discountPercent,
            IsDefault = isDefault,
            SortOrder = sortOrder,
            CreatedAt = now,
            UpdatedAt = now
        };
    }

    public void Update(
        string name,
        decimal discountPercent,
        bool isDefault,
        int sortOrder)
    {
        Name = name.Trim();
        DiscountPercent = discountPercent;
        IsDefault = isDefault;
        SortOrder = sortOrder;
        UpdatedAt = DateTime.UtcNow;
    }
}
