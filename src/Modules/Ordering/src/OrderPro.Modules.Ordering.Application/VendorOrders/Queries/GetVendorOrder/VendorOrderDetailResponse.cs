using System.Text.Json.Serialization;
using OrderPro.Modules.Ordering.Application.VendorOrders.Queries.GetVendorOrders;

namespace OrderPro.Modules.Ordering.Application.VendorOrders.Queries.GetVendorOrder;

public sealed record VendorOrderOrderRef(Guid Id, string Status, string Currency);

public sealed record VendorOrderRecipientResponse(string Name, string Phone, string Address);

public sealed record VendorOrderProductRef(Guid Id, string Name, string Sku, string Unit);

public sealed record VendorOrderLineDetailResponse(
    Guid Id,
    Guid VendorProductId,
    Guid PriceId,
    VendorOrderProductRef Product,
    int Quantity,
    long UnitPriceMinorUnits,
    long UnitCostMinorUnits,
    long DiscountMinorUnits,
    decimal TaxPercent,
    long TaxMinorUnits,
    string Currency,
    string PricingSource,
    string PricingReference,
    DateTime PricedAtUtc,
    DateTime PriceValidFromUtc,
    DateTime? PriceValidUntilUtc,
    int FulfilledQuantity,
    int BackorderedQuantity,
    int DamagedQuantity);

public sealed record VendorOrderDetailResponse(
    Guid Id,
    string Status,
    long SubtotalMinorUnits,
    long DiscountMinorUnits,
    long TaxMinorUnits,
    long TotalMinorUnits,
    string Notes,
    string RowVersion,
    DateTime CreatedAt,
    DateTime UpdatedAt,
    VendorOrderOrderRef Order,
    VendorOrderVendorBranchRef VendorBranch,
    VendorOrderNamedRef PaymentMethod,
    VendorOrderNamedRef DeliveryMethod,
    VendorOrderNamedRef User,
    VendorOrderNamedRef Customer,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    VendorOrderNamedRef? Store,
    VendorOrderRecipientResponse Recipient,
    IReadOnlyList<VendorOrderLineDetailResponse> Lines);
