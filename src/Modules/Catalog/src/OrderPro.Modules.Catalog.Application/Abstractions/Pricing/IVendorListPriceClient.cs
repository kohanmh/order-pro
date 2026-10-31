using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Catalog.Application.Abstractions.Pricing;

public sealed record CatalogVendorListPrice(Guid ProductId, decimal Price, Guid VendorId);

public sealed record CatalogVendorListPriceItem(Guid ProductId, int Quantity);

public interface IVendorListPriceClient
{
    Task<Result<IReadOnlyList<CatalogVendorListPrice>>> GetAsync(
        IReadOnlyList<CatalogVendorListPriceItem> items,
        Guid? vendorId,
        Guid? customerId,
        Guid? storeId,
        CancellationToken cancellationToken);
}
