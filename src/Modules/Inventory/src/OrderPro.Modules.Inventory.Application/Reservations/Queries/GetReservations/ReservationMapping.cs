using OrderPro.Modules.Catalog.PublicApi;

namespace OrderPro.Modules.Inventory.Application.Reservations.Queries.GetReservations;

internal static class ReservationMapping
{
    internal static async Task<IReadOnlyDictionary<Guid, CatalogProductLookupItem>> LoadProductsAsync(
        ICatalogProductDirectoryApi catalog,
        IEnumerable<Guid> productIds,
        CancellationToken cancellationToken)
    {
        Guid[] ids = [.. productIds.Where(id => id != Guid.Empty).Distinct()];
        if (ids.Length == 0)
        {
            return new Dictionary<Guid, CatalogProductLookupItem>();
        }

        IReadOnlyList<CatalogProductLookupItem> products =
            await catalog.LookupProductsAsync(ids, cancellationToken);

        return products
            .Where(item => item.Id != Guid.Empty)
            .GroupBy(item => item.Id)
            .ToDictionary(group => group.Key, group => group.First());
    }

    internal static ReservationAdminResponse Map(
        ReservationRow row,
        IReadOnlyDictionary<Guid, CatalogProductLookupItem> products)
    {
        products.TryGetValue(row.ProductId, out CatalogProductLookupItem? product);
        return new(
            row.Id,
            row.StockId,
            row.OrderItemId,
            row.Quantity,
            row.Status,
            row.ExpiresAtUtc,
            new ReservationNamedRef(row.ProductId, product?.Name ?? string.Empty),
            new ReservationNamedRef(row.WarehouseId, row.WarehouseName ?? string.Empty));
    }
}
