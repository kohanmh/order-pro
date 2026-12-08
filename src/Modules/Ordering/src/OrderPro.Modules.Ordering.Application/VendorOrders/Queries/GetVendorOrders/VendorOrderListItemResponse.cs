using System.Text.Json.Serialization;

namespace OrderPro.Modules.Ordering.Application.VendorOrders.Queries.GetVendorOrders;

public sealed record VendorOrderNamedRef(Guid Id, string Name);

public sealed record VendorOrderVendorBranchRef(
    Guid Id,
    string Name,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    VendorOrderNamedRef? Vendor);

public sealed record VendorOrderListItemResponse(
    Guid Id,
    string Status,
    long SubtotalMinorUnits,
    string RowVersion,
    DateTime CreatedAtUtc,
    VendorOrderVendorBranchRef VendorBranch,
    VendorOrderNamedRef PaymentMethod,
    VendorOrderNamedRef DeliveryMethod,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    VendorOrderNamedRef? Customer,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    VendorOrderNamedRef? Store);
