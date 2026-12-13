namespace OrderPro.Modules.Catalog.Application.Products.Queries.GetProductLookups;

public sealed record ProductLookupItemResponse
{
    public Guid Id { get; init; }
    public string Name { get; init; } = string.Empty;
    public string Sku { get; init; } = string.Empty;
    public int MinOrderQuantity { get; init; }
    public int MaxOrderQuantity { get; init; }
    public int PackSize { get; init; }

    public int PiecesPerCarton { get; init; }
    public decimal BasePrice { get; init; }
    public decimal TaxPercent { get; init; }
    public Guid? VendorId { get; init; }
    public bool IsActive { get; init; } = true;
}
