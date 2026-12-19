using OrderPro.Modules.Customers.Domain.Stores.StoreCategoryMemberships;
using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Customers.Domain.StoreCategories;

public sealed class StoreCategory : AggregateRoot<Guid>
{
    private readonly List<StoreCategoryMembership> _memberships = [];

    private StoreCategory()
    {
    }

    private StoreCategory(
        Guid id,
        string name,
        decimal discountPercent,
        bool isDefault,
        int sortOrder,
        DateTime now)
        : base(id)
    {
        Name = name.Trim();
        DiscountPercent = discountPercent;
        IsDefault = isDefault;
        SortOrder = sortOrder;
        CreatedAt = now;
        UpdatedAt = now;
    }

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

        return new StoreCategory(
            Guid.NewGuid(),
            name,
            discountPercent,
            isDefault,
            sortOrder,
            now);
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
