namespace OrderPro.Modules.Catalog.Application.Products.Queries.GetProduct;

public sealed record ProductVendorSummaryResponse(
    Guid Id,
    string Name,
    string? ImagePath);
