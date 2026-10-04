using System.Text.Json.Serialization;

namespace OrderPro.Modules.Ordering.Application.Admin;

public sealed record AdminOrderNamedRef(Guid Id, string Name);

public sealed record AdminOrderRecipientResponse(
    string Name,
    string Phone,
    string Address);

public sealed record AdminOrderProductRef(
    Guid Id,
    string Name,
    string Sku,
    string Unit);

public sealed record AdminOrderStatusHistoryResponse(
    Guid Id,
    string FromStatus,
    string ToStatus,
    DateTime OccurredAtUtc);

public sealed record AdminOrderVendorGroupResponse(
    AdminOrderNamedRef Vendor,
    IReadOnlyList<AdminOrderLineResponse> Lines);

public sealed record AdminOrderDetailResponse(
    Guid Id,
    string Status,
    long SubtotalMinorUnits,
    long DiscountMinorUnits,
    long TaxMinorUnits,
    long TotalMinorUnits,
    string Currency,
    DateTime CreatedAtUtc,
    Guid? DiscountReservationId,
    string RowVersion,
    AdminOrderNamedRef User,
    AdminOrderNamedRef Customer,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    AdminOrderNamedRef? Store,
    AdminOrderRecipientResponse Recipient,
    IReadOnlyList<AdminOrderVendorGroupResponse> OrderLines,
    IReadOnlyList<AdminOrderStatusHistoryResponse> StatusHistory);
