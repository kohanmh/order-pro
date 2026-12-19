using OrderPro.Modules.Customers.Domain.Customers.CustomerCategoryMemberships;

namespace OrderPro.Modules.Customers.Domain.CustomerCategories;

public sealed class CustomerCategory : AggregateRoot<Guid>
{
    private readonly List<CustomerCategoryMembership> _memberships = [];

    private CustomerCategory()
    {
    }

    private CustomerCategory(
        Guid id,
        string name,
        string slug,
        string description,
        string color,
        int sortOrder,
        DateTime createdAt)
        : base(id)
    {
        Name = name.Trim();
        Slug = slug.Trim().ToLowerInvariant();
        Description = description?.Trim() ?? string.Empty;
        Color = color.Trim();
        SortOrder = sortOrder;
        IsActive = true;
        CreatedAt = createdAt;
    }

    public string Name { get; private set; } = null!;
    public string Slug { get; private set; } = null!;
    public string Description { get; private set; } = null!;
    public string Color { get; private set; } = null!;
    public int SortOrder { get; private set; }
    public bool IsActive { get; private set; }
    public DateTime CreatedAt { get; private set; }
    public byte[] RowVersion { get; private set; } = null!;

    public IReadOnlyCollection<CustomerCategoryMembership> Memberships => _memberships.AsReadOnly();

    public static CustomerCategory Create(
        string name,
        string slug,
        string description,
        string color,
        int sortOrder,
        DateTime createdAt)
    {
        return new CustomerCategory(
            Guid.NewGuid(),
            name,
            slug,
            description,
            color,
            sortOrder,
            createdAt);
    }

    public void Update(
        string name,
        string slug,
        string description,
        string color,
        int sortOrder)
    {
        Name = name.Trim();
        Slug = slug.Trim().ToLowerInvariant();
        Description = description?.Trim() ?? string.Empty;
        Color = color.Trim();
        SortOrder = sortOrder;
    }

    public void SetActive(bool isActive)
    {
        IsActive = isActive;
    }
}
