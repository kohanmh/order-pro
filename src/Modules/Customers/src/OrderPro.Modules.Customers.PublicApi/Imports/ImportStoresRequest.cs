namespace OrderPro.Modules.Customers.PublicApi;

public sealed record ImportStoresRequest(IReadOnlyList<ImportCustomersStoreItem> Items);

public sealed record ImportCustomersStoreItem(
    Guid Id,
    int Action,
    string IdempotencyKey,
    Guid CustomerId,
    string Name,
    string Code,
    string Phone = "",
    string? Fax = null,
    string Address = "",
    string PostalCode = "",
    decimal? Latitude = null,
    decimal? Longitude = null,
    int? CityId = null,
    string TagCode = "",
    string? NfcTagGuid = null,
    string? VisitQrCode = null,
    string? Description = null,
    decimal DiscountPercent = 0,
    bool IsActive = true);

public static class StoreImportActions
{
    public const int Upsert = 1;
    public const int Update = 2;
    public const int Archive = 3;
}
