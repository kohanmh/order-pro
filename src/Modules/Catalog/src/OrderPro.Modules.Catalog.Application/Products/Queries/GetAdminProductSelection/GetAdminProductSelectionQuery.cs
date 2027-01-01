using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Catalog.Application.Products.Queries.GetAdminProductSelection;

public sealed record ProductSelectionResponse(Guid Id, string RowVersion);

public sealed record GetAdminProductSelectionQuery(
    string SearchTerm = "",
    bool? HasImage = null,
    Guid? CategoryId = null,
    Guid? BrandId = null,
    Guid? TaxRateId = null,
    bool? IsActive = null,
    string? Unit = null,
    string? CategoryIds = null,
    string? Sku = null,
    string? Barcode = null,
    Guid? VendorId = null) : IQuery<IReadOnlyList<ProductSelectionResponse>>;
