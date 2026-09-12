namespace OrderPro.Modules.Customers.Domain.CustomerCategories;

public sealed class CustomerCategory
{
    private CustomerCategory() { }
    public Guid Id { get; private set; }
    public string Name { get; private set; }
    public string Slug { get; private set; }
    public string Description { get; private set; }
    public string Color { get; private set; }
    public int SortOrder { get; private set; }
    public bool IsActive { get; private set; }
    public DateTime CreatedAt { get; private set; }
    public byte[] RowVersion { get; private set; }

    public static CustomerCategory Create(
        string name,
        string slug,
        string description,
        string color,
        int sortOrder,
        DateTime createdAt)
    {
        return new CustomerCategory
        {
            Id = Guid.NewGuid(),
            Name = name.Trim(),
            Slug = slug.Trim().ToLowerInvariant(),
            Description = description?.Trim() ?? string.Empty,
            Color = color.Trim(),
            SortOrder = sortOrder,
            IsActive = true,
            CreatedAt = createdAt
        };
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
}