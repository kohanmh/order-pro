using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Customers.Application.Stores.Commands.ImportStores;

public sealed record ImportStoresCommand(IReadOnlyList<ImportStoreItem> Items)
    : ICommand<ImportStoresResult>;

public sealed record ImportStoreItem(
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

public sealed record ImportStoresResult(IReadOnlyList<ImportStoreItemResult> Results);

public sealed record ImportStoreItemResult(Guid Id, bool Succeeded, string? ErrorCode = null);

public static class ImportStoreActions
{
    public const int Upsert = 1;
    public const int Update = 2;
    public const int Archive = 3;
}
