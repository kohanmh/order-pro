namespace OrderPro.Modules.Customers.Domain.Customers;

public sealed class Store
{
    private Store() { }
    public Guid Id { get; private set; }
    public Guid CustomerId { get; private set; }
    public string Name { get; private set; }
    public string Code { get; private set; }
    public string Phone { get; private set; }
    public string? Fax { get; private set; }
    public string Address { get; private set; }
    public string PostalCode { get; private set; }
    public decimal? Latitude { get; private set; }
    public decimal? Longitude { get; private set; }
    public int? CityId { get; private set; }
    public string TagCode { get; private set; }
    public string NfcTagGuid { get; private set; }
    public string VisitQrCode { get; private set; }
    public string Description { get; private set; }
    public decimal DiscountPercent { get; private set; }
    public bool IsActive { get; private set; }
    public DateTime CreatedAt { get; private set; }
    public DateTime UpdatedAt { get; private set; }
    public byte[] RowVersion { get; private set; }

    public static Store Create(string name, string code)
    {
        return new Store
        {
            Id = Guid.NewGuid(),
            Name = name,
            Code = code
        };
    }
}