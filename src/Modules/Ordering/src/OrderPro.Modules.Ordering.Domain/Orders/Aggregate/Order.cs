using OrderPro.Modules.Ordering.Domain.DeliveryAssignments;
using OrderPro.Modules.Ordering.Domain.Orders.Events;
using OrderPro.Modules.Ordering.Domain.Orders.OrderLines;
using OrderPro.Modules.Ordering.Domain.Orders.OrderStatusHistories;
using OrderPro.Modules.Ordering.Domain.ReturnRequests;
using OrderPro.Modules.Ordering.Domain.Shipments;
using OrderPro.Modules.Ordering.Domain.VendorOrders;

namespace OrderPro.Modules.Ordering.Domain.Orders;

public sealed class Order : AggregateRoot<Guid>
{
    private readonly List<OrderLine> _lines = [];
    private readonly List<OrderStatusHistory> _statusHistory = [];
    private readonly List<VendorOrder> _vendorOrders = [];
    private readonly List<Shipment> _shipments = [];
    private readonly List<ReturnRequest> _returnRequests = [];

    private Order()
    {
    }
    private Order(
            Guid id,
            Guid userId,
            Guid? createdByUserId,
            Guid? visitId,
            Guid customerId,
            Guid? storeId,
            DateTime now) : base(id)
    {
        UserId = userId;
        CreatedByUserId = createdByUserId is null || createdByUserId == Guid.Empty
            ? userId
            : createdByUserId;
        VisitId = visitId is null || visitId == Guid.Empty ? null : visitId;
        CustomerId = customerId;
        StoreId = storeId;
        DeliveryAddressSnapshot = string.Empty;
        RecipientNameSnapshot = string.Empty;
        RecipientPhoneSnapshot = string.Empty;
        CustomerNameSnapshot = string.Empty;
        StoreNameSnapshot = string.Empty;
        VendorNameSnapshot = string.Empty;
        CustomerNationalCodeSnapshot = string.Empty;
        CustomerEconomicCodeSnapshot = string.Empty;
        CustomerAddressSnapshot = string.Empty;
        CustomerPostalCodeSnapshot = string.Empty;
        StoreAddressSnapshot = string.Empty;
        Status = OrderStatus.Draft;
        Currency = "IRR";
        InventoryReservationMode = InventoryReservationMode.LegacyAsync;
        CreatedAtUtc = now;
    }
    public Guid UserId { get; private set; }
    public Guid? CreatedByUserId { get; private set; }
    public Guid? VisitId { get; private set; }
    public Guid CustomerId { get; private set; }
    public Guid? StoreId { get; private set; }
    public string DeliveryAddressSnapshot { get; private set; } = null!;
    public string RecipientNameSnapshot { get; private set; } = null!;
    public string RecipientPhoneSnapshot { get; private set; } = null!;
    public string CustomerNameSnapshot { get; private set; } = null!;
    public string StoreNameSnapshot { get; private set; } = null!;
    public string VendorNameSnapshot { get; private set; } = null!;
    public string CustomerNationalCodeSnapshot { get; private set; } = null!;
    public string CustomerEconomicCodeSnapshot { get; private set; } = null!;
    public string CustomerAddressSnapshot { get; private set; } = null!;
    public string CustomerPostalCodeSnapshot { get; private set; } = null!;
    public string StoreAddressSnapshot { get; private set; } = null!;
    public OrderStatus Status { get; private set; }
    public long SubtotalMinorUnits { get; private set; }
    public long DiscountMinorUnits { get; private set; }
    public long TaxMinorUnits { get; private set; }
    public long TotalMinorUnits { get; private set; }
    public Guid? DiscountReservationId { get; private set; }
    public string Currency { get; private set; } = null!;
    public string? TrackingCode { get; private set; }
    public string? P_SaleDocState { get; private set; }
    public string? P_SaleDocDesc { get; private set; }
    public string? P_whDisDate { get; private set; }
    public string? P_DistName { get; private set; }
    public string? P_whDisCode { get; private set; }
    public string? P_DriverName { get; private set; }
    public decimal? P_DistID { get; private set; }
    public decimal? P_DriverID { get; private set; }
    public string? P_SaledocID { get; private set; }
    public string? P_SaleDocCode { get; private set; }
    public long? DistributorOTP { get; private set; }
    public DateTime? DistributorOTPVerfiy { get; private set; }
    public DateTime CreatedAtUtc { get; private set; }
    public InventoryReservationMode InventoryReservationMode { get; private set; }
    public byte[] RowVersion { get; private set; } = [];

    public IReadOnlyCollection<OrderLine> Lines => _lines.AsReadOnly();
    public IReadOnlyCollection<OrderStatusHistory> StatusHistory => _statusHistory.AsReadOnly();
    public IReadOnlyCollection<VendorOrder> VendorOrders => _vendorOrders.AsReadOnly();
    public IReadOnlyCollection<Shipment> Shipments => _shipments.AsReadOnly();
    public IReadOnlyCollection<ReturnRequest> ReturnRequests => _returnRequests.AsReadOnly();
    public DeliveryAssignment? DeliveryAssignment { get; private set; }

    public static Result<Order> Create(
        Guid userId,
        Guid customerId,
        DateTime now,
        Guid? storeId = null,
        Guid? createdByUserId = null,
        Guid? visitId = null,
        Guid? orderId = null)
    {
        if (customerId == Guid.Empty)
        {
            return Result.Failure<Order>(OrderErrors.CustomerRequired);
        }

        Guid id = orderId is Guid explicitId && explicitId != Guid.Empty
            ? explicitId
            : Guid.NewGuid();
        return new Order(id, userId, createdByUserId, visitId, customerId, storeId, now);
    }

    public void CaptureCheckoutSnapshot(
        string deliveryAddress,
        string recipientName,
        string recipientPhone,
        string customerName,
        string storeName,
        string vendorName,
        string customerNationalCode,
        string customerEconomicCode,
        string customerAddress,
        string customerPostalCode,
        string storeAddress)
    {
        DeliveryAddressSnapshot = deliveryAddress.Trim();
        RecipientNameSnapshot = recipientName.Trim();
        RecipientPhoneSnapshot = recipientPhone.Trim();
        CustomerNameSnapshot = customerName.Trim();
        StoreNameSnapshot = storeName.Trim();
        VendorNameSnapshot = vendorName.Trim();
        CustomerNationalCodeSnapshot = customerNationalCode.Trim();
        CustomerEconomicCodeSnapshot = customerEconomicCode.Trim();
        CustomerAddressSnapshot = customerAddress.Trim();
        CustomerPostalCodeSnapshot = customerPostalCode.Trim();
        StoreAddressSnapshot = storeAddress.Trim();
    }

    public Result AddLine(
        Guid productId,
        Guid vendorProductId,
        Guid priceId,
        int quantity,
        long unitPriceMinorUnits,
        string currency,
        DateTime pricedAtUtc,
        DateTime validFromUtc,
        DateTime? validUntilUtc,
        Guid? vendorBranchId = null)
    {
        Result<OrderLine> line = OrderLine.Create(
            Id,
            productId,
            vendorProductId,
            priceId,
            quantity,
            unitPriceMinorUnits,
            currency,
            pricedAtUtc,
            validFromUtc,
            validUntilUtc,
            vendorBranchId);

        if (line.IsFailure)
        {
            return line;
        }

        if (_lines.Count > 0 && !string.Equals(Currency, line.Value.Currency, StringComparison.Ordinal))
        {
            return Result.Failure(OrderErrors.CurrencyMismatch);
        }

        if (_lines.Any(x => x.Id == line.Value.Id))
        {
            return Result.Failure(OrderErrors.DuplicateLine);
        }

        _lines.Add(line.Value);
        Currency = line.Value.Currency;
        RecalculateTotals();
        return Result.Success();
    }

    public Result AddQuotedLine(
        Guid productId,
        Guid vendorProductId,
        Guid priceId,
        int quantity,
        long unitPriceMinorUnits,
        string currency,
        DateTime pricedAtUtc,
        DateTime validFromUtc,
        DateTime? validUntilUtc,
        Guid? vendorBranchId,
        long unitCostMinorUnits,
        string pricingSource,
        string pricingReference,
        string productNameSnapshot,
        string productSkuSnapshot,
        string unitSnapshot,
        string vendorNameSnapshot,
        long discountMinorUnits,
        decimal taxPercent,
        long taxMinorUnits)
    {
        Result<OrderLine> line = OrderLine.Create(
            Id,
            productId,
            vendorProductId,
            priceId,
            quantity,
            unitPriceMinorUnits,
            currency,
            pricedAtUtc,
            validFromUtc,
            validUntilUtc,
            vendorBranchId,
            unitCostMinorUnits,
            pricingSource,
            pricingReference,
            productNameSnapshot,
            productSkuSnapshot,
            unitSnapshot,
            vendorNameSnapshot,
            discountMinorUnits,
            taxPercent,
            taxMinorUnits);

        if (line.IsFailure)
        {
            return line;
        }

        if (_lines.Count > 0 && !string.Equals(Currency, line.Value.Currency, StringComparison.Ordinal))
        {
            return Result.Failure(OrderErrors.CurrencyMismatch);
        }

        _lines.Add(line.Value);
        Currency = line.Value.Currency;
        RecalculateTotals();
        return Result.Success();
    }

    public void AttachDiscountReservation(Guid reservationId) => DiscountReservationId = reservationId;

    public void SetInventoryReservationMode(InventoryReservationMode mode) =>
        InventoryReservationMode = mode;

    public void RecordHistory(OrderStatusHistory history)
    {
        ArgumentNullException.ThrowIfNull(history);
        _statusHistory.Add(history);
    }

    public Result Submit()
    {
        if (_lines.Count == 0)
        {
            return Result.Failure(OrderErrors.EmptyOrder);
        }

        if (Status != OrderStatus.Draft)
        {
            return Result.Failure(OrderErrors.OnlyDraftCanSubmit);
        }

        Status = OrderStatus.Pending;

        Raise(new OrderSubmittedDomainEvent(Id));

        return Result.Success();
    }

    public Result Transition(OrderStatus next)
    {
        Result allowed = OrderLifecycle.EnsureTransition(Status, next);
        if (allowed.IsFailure)
        {
            return allowed;
        }

        Status = next;
        return Result.Success();
    }

    public void RecordCompleted() => Raise(new OrderCompletedDomainEvent(Id));

    public void RecordCanceled(string reason) => Raise(new OrderCanceledDomainEvent(Id, reason));

    private void RecalculateTotals()
    {
        SubtotalMinorUnits = _lines.Sum(x => x.UnitPriceMinorUnits * x.Quantity);
        DiscountMinorUnits = _lines.Sum(x => x.DiscountMinorUnits);
        TaxMinorUnits = _lines.Sum(x => x.TaxMinorUnits);
        TotalMinorUnits = checked(SubtotalMinorUnits - DiscountMinorUnits + TaxMinorUnits);
    }
}
