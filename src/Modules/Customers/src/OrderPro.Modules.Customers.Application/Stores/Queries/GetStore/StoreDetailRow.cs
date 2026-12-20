using OrderPro.Modules.Customers.Domain.StoreCategories;
using OrderPro.Modules.Customers.Domain.Stores;
using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Customers.Application.Stores.Queries.GetStore;

internal sealed record StoreDetailRow(
    Guid Id,
    Guid CustomerId,
    string? CustomerName,
    string Name,
    string Code,
    string Phone,
    string? Fax,
    string Address,
    string PostalCode,
    decimal? Latitude,
    decimal? Longitude,
    string TagCode,
    string NfcTagUid,
    string VisitQrCode,
    string Description,
    decimal DiscountPercent,
    bool IsActive,
    DateTime CreatedAt,
    byte[] RowVersion,
    int? CityId,
    string? CityName,
    string? InitialCoverage);
