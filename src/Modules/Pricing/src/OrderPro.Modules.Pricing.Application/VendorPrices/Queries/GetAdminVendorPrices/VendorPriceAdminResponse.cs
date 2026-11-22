using System.Text.Json.Serialization;

namespace OrderPro.Modules.Pricing.Application.VendorPrices.Queries.GetAdminVendorPrices;

public sealed record NamedRef(Guid Id, string Name);

public sealed record VendorPriceAdminResponse(
    Guid Id,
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
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    NamedRef? Customer,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    NamedRef? Store,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    NamedRef? Vendor,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    NamedRef? VendorBranch,
    NamedRef VendorProduct);
