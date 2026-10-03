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
    bool IsActive,
    DateTime CreatedAtUtc,
    string RowVersion,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    VendorPriceNamedRef? Customer,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    VendorPriceNamedRef? Store,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    VendorPriceNamedRef? Product,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    VendorPriceNamedRef? Vendor);
