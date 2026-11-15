namespace OrderPro.Modules.DataImport.Infrastructure.Apply.Stores;

internal sealed partial class StoresImportApplicator
{
    private sealed record StagedStore(
        Guid Id,
        Guid CustomerId,
        string Name,
        string Code,
        string Phone,
        string? Fax,
        string Address,
        string PostalCode,
        decimal? Latitude,
        decimal? Longitude,
        int? CityId,
        string TagCode,
        string? NfcTagGuid,
        string? VisitQrCode,
        string? Description,
        decimal DiscountPercent,
        bool IsActive,
        int DMLTypeID);
}
