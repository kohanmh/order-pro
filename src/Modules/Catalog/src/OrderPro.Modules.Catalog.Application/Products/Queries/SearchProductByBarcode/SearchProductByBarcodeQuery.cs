using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.Modules.Catalog.Application.Products.Queries.Shared;

namespace OrderPro.Modules.Catalog.Application.Products.Queries.SearchProductByBarcode;

public sealed record SearchProductByBarcodeQuery(
    string Barcode,
    Guid CustomerId,
    Guid StoreId,
    Guid UserId,
    IReadOnlySet<Guid>? VisitorProductIds = null,
    Guid? VisitorVendorBranchId = null) : IQuery<ProductCardResponse>;
