using System.Text.Json.Serialization;

namespace OrderPro.Modules.Pricing.Application.VendorPrices.Queries.GetAdminVendorPrices;

public sealed record VendorPriceNamedRef(Guid Id, string Name);

public sealed record VendorPriceAdminResponse(
    Guid Id,
    Guid VendorProductId,
    int MinimumQuantity,
    decimal Price,
    decimal UnitCost,
    DateTime ValidFromUtc,
    DateTime? ValidUntilUtc,
    DateTime? ValidToUtc,
    bool IsActive,
    DateTime CreatedAtUtc,
    string RowVersion,
    string ScopeKind,
    Guid? CustomerId,
    string? CustomerName,
    Guid? StoreId,
    string? StoreName,
    Guid? CreatedByUserId,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    VendorPriceNamedRef? Customer,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    VendorPriceNamedRef? Store,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    VendorPriceNamedRef? Product,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    VendorPriceNamedRef? Vendor,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    VendorPriceNamedRef? VendorProduct,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    string? VendorProductLabel);
