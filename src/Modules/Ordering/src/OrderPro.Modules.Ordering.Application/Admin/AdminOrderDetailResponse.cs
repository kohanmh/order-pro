using System.Text.Json.Serialization;

namespace OrderPro.Modules.Ordering.Application.Admin;

public sealed record AdminOrderCustomerResponse(
    Guid Id,
    string Name,
    string NationalCode,
    string EconomicCode,
    string Address,
    string PostalCode);

public sealed record AdminOrderStoreResponse(
    Guid Id,
    string Name,
    string Address);

public sealed record AdminOrderVendorResponse(string Name);

public sealed record AdminOrderUserResponse(
    Guid Id,
    string Name,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    string? Mobile = null);

public sealed record AdminOrderRecipientResponse(
    string Name,
    string Phone,
    string Address);

public sealed record AdminOrderProductRef(
    Guid Id,
    string Name,
    string Sku,
    string Unit);

public sealed record AdminOrderVendorBranchRef(Guid Id);

public sealed record AdminOrderStatusHistoryResponse(
    Guid Id,
    string FromStatus,
    string ToStatus,
    DateTime OccurredAtUtc);

public sealed record AdminOrderVendorBranchGroupResponse(
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    AdminOrderVendorBranchRef? VendorBranch,
    AdminOrderVendorResponse Vendor,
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
    AdminOrderCustomerResponse Customer,
    AdminOrderUserResponse User,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    AdminOrderStoreResponse? Store,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    AdminOrderVendorResponse? Vendor,
    AdminOrderRecipientResponse Recipient,
    IReadOnlyList<AdminOrderVendorBranchGroupResponse> OrderLines,
    IReadOnlyList<AdminOrderStatusHistoryResponse> StatusHistory);
