using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Customers.Domain.StoreCategories;

public sealed class StoreCategory : Entity
{
    private StoreCategory()
    {

    }
    public Guid Id { get; set; }
    public string Name { get; private set; }
    public decimal DiscountPercent { get; private set; }
    public bool IsDefault { get; private set; }
    public int SortOrder { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset UpdatedAt { get; private set; }
    public byte[] RowVersion { get; private set; } = null!;

    public static StoreCategory Create(
        string name,
        decimal discountPercent,
        bool isDefault,
        int sortOrder = 0)
    {
        return new StoreCategory
        {
            Name = name.Trim(),
            DiscountPercent = discountPercent,
            IsDefault = isDefault,
            SortOrder = sortOrder,
            CreatedAt = DateTimeOffset.UtcNow,
            UpdatedAt = DateTimeOffset.UtcNow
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
        UpdatedAt = DateTimeOffset.UtcNow;
    }
}