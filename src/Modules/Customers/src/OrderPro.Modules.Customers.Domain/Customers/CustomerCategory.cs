namespace OrderPro.Modules.Customers.Domain.Customers;

public sealed class CustomerCategory
{
    public Guid Id { get; set; }
    public string Name { get; set; }
    public string Slug { get; set; }
    public string Description { get; set; }
    public string Color { get; set; }
    public int SortOrder { get; set; }
    public bool IsActive { get; set; }
    public DateTime CreatedAt { get; set; }
    public byte[] RowVersion { get; set; }
}