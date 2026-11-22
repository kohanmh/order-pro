namespace OrderPro.Modules.Pricing.Application.VendorPrices.Queries.GetAdminVendorPrices;

internal sealed record PriceRow(
    Guid Id,
    Guid VendorProductId,
    Guid? CustomerId,
    Guid? StoreId,
    int MinimumQuantity,
    decimal Price,
    decimal UnitCost,
    DateTime ValidFromUtc,
    DateTime? ValidUntilUtc,
    bool IsActive,
    DateTime CreatedAtUtc,
    byte[] RowVersion,
    Guid ProductId,
    Guid? VendorBranchId,
    string? VendorBranchName,
    Guid? VendorId,
    string? VendorName);

internal static class VendorPriceAdminMapping
{
    public static IReadOnlyList<VendorPriceAdminResponse> ToResponses(
        IReadOnlyList<PriceRow> rows,
        IReadOnlyDictionary<Guid, string> customers,
        IReadOnlyDictionary<Guid, string> stores,
        IReadOnlyDictionary<Guid, string> products) =>
        [.. rows.Select(row => ToResponse(row, customers, stores, products))];

    public static VendorPriceAdminResponse ToResponse(
        PriceRow row,
        IReadOnlyDictionary<Guid, string> customers,
        IReadOnlyDictionary<Guid, string> stores,
        IReadOnlyDictionary<Guid, string> products) =>
        new(
            row.Id,
            row.MinimumQuantity,
            row.Price,
            row.UnitCost,
            row.ValidFromUtc,
            row.ValidUntilUtc,
            row.ValidUntilUtc,
            row.IsActive,
            row.CreatedAtUtc,
            row.RowVersion is { Length: > 0 } version ? Convert.ToBase64String(version) : string.Empty,
            ScopeKind(row.CustomerId, row.StoreId),
            Named(row.CustomerId, customers),
            Named(row.StoreId, stores),
            row.VendorId is Guid vendorId && vendorId != Guid.Empty
                ? new NamedRef(vendorId, row.VendorName ?? string.Empty)
                : null,
            row.VendorBranchId is Guid branchId && branchId != Guid.Empty
                ? new NamedRef(branchId, row.VendorBranchName ?? string.Empty)
                : null,
            new NamedRef(row.VendorProductId, products.GetValueOrDefault(row.ProductId) ?? string.Empty));

    private static string ScopeKind(Guid? customerId, Guid? storeId) => (storeId, customerId) switch
    {
        (not null, _) => "store",
        (_, not null) => "customer",
        _ => "global"
    };

    private static NamedRef? Named(Guid? id, IReadOnlyDictionary<Guid, string> names)
    {
        if (id is not Guid value || value == Guid.Empty)
        {
            return null;
        }

        return new NamedRef(value, names.GetValueOrDefault(value) ?? string.Empty);
    }
}
