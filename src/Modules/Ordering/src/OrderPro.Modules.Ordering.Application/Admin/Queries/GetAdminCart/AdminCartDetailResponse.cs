using System.Text.Json.Serialization;

namespace OrderPro.Modules.Ordering.Application.Admin.Queries.GetAdminCart;

public sealed record AdminCartNamedRef(Guid Id, string Name);

public sealed record AdminCartVendorGroupResponse(
    AdminCartNamedRef Vendor,
    IReadOnlyList<AdminCartDetailItemResponse> Items);

public sealed record AdminCartDetailItemResponse(
    Guid Id,
    Guid ProductId,
    AdminCartNamedRef Product,
    Guid VendorProductId,
    Guid PriceId,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    AdminCartNamedRef? VendorBranch,
    int Quantity,
    int ProductMinimumQuantity,
    int ProductMaximumQuantity,
    int PackSize,
    int OfferMinimumQuantity,
    long UnitPriceMinorUnits,
    long TotalMinorUnits,
    string Currency,
    DateTime PricedAtUtc,
    DateTime PriceValidFromUtc,
    DateTime? PriceValidUntilUtc,
    string RowVersion);

public sealed record AdminCartDetailResponse(
    Guid Id,
    AdminCartNamedRef User,
    AdminCartNamedRef Customer,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    AdminCartNamedRef? Store,
    IReadOnlyList<string> CouponCodes,
    DateTime CreatedAt,
    DateTime UpdatedAt,
    string RowVersion,
    IReadOnlyList<AdminCartVendorGroupResponse> Items);
