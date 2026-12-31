using OrderPro.Modules.Ordering.Domain.DeliveryMethods;
using OrderPro.Modules.Ordering.Domain.Orders;
using OrderPro.Modules.Ordering.Domain.PaymentMethods;

namespace OrderPro.Modules.Ordering.Domain.VendorOrders;

public sealed class VendorOrder : AggregateRoot<Guid>
{
    private VendorOrder()
    {
    }

    private VendorOrder(
        Guid id,
        Guid orderId,
        Guid vendorBranchId,
        Guid paymentMethodId,
        Guid deliveryMethodId,
        long subtotal,
        string notes,
        DateTime now)
        : base(id)
    {
        OrderId = orderId;
        VendorBranchId = vendorBranchId;
        PaymentMethodId = paymentMethodId;
        DeliveryMethodId = deliveryMethodId;
        SubtotalMinorUnits = subtotal;
        TotalMinorUnits = subtotal;
        Notes = notes.Trim();
        Status = VendorOrderStatus.Pending;
        CreatedAtUtc = now;
        UpdatedAtUtc = now;
    }

    public Guid OrderId { get; private set; }
    public Guid VendorBranchId { get; private set; }
    public VendorOrderStatus Status { get; private set; }
    public Guid PaymentMethodId { get; private set; }
    public Guid DeliveryMethodId { get; private set; }
    public string Notes { get; private set; } = null!;
    public long SubtotalMinorUnits { get; private set; }
    public long DiscountMinorUnits { get; private set; }
    public long TaxMinorUnits { get; private set; }
    public long TotalMinorUnits { get; private set; }
    public DateTime CreatedAtUtc { get; private set; }
    public DateTime UpdatedAtUtc { get; private set; }
    public byte[] RowVersion { get; private set; } = [];

    public Order Order { get; private set; } = null!;
    public PaymentMethod PaymentMethod { get; private set; } = null!;
    public DeliveryMethod DeliveryMethod { get; private set; } = null!;

    public static Result<VendorOrder> Create(
        Guid orderId,
        Guid vendorBranchId,
        Guid paymentMethodId,
        Guid deliveryMethodId,
        long subtotal,
        string notes,
        DateTime now)
    {
        if (subtotal < 0)
        {
            return Result.Failure<VendorOrder>(VendorOrderErrors.NegativeSubtotal);
        }

        return new VendorOrder(
            Guid.NewGuid(),
            orderId,
            vendorBranchId,
            paymentMethodId,
            deliveryMethodId,
            subtotal,
            notes,
            now);
    }

    public Result SetFinancialSnapshot(long discount, long tax)
    {
        if (discount < 0 || discount > SubtotalMinorUnits || tax < 0)
        {
            return Result.Failure(VendorOrderErrors.InvalidTotals);
        }

        DiscountMinorUnits = discount;
        TaxMinorUnits = tax;
        TotalMinorUnits = checked(SubtotalMinorUnits - discount + tax);
        return Result.Success();
    }

    public Result Transition(string action, DateTime now)
    {
        VendorOrderStatus? next = (Status, action) switch
        {
            (VendorOrderStatus.Pending, "approve") => VendorOrderStatus.Approved,
            (VendorOrderStatus.Pending, "reject") => VendorOrderStatus.Rejected,
            (VendorOrderStatus.Pending, "cancel") => VendorOrderStatus.Cancelled,
            (VendorOrderStatus.Approved, "process") => VendorOrderStatus.Processing,
            (VendorOrderStatus.Approved, "cancel") => VendorOrderStatus.Cancelled,
            (VendorOrderStatus.Processing, "ship") => VendorOrderStatus.Shipped,
            (VendorOrderStatus.Shipped, "deliver") => VendorOrderStatus.Delivered,
            _ => null
        };

        if (next is null)
        {
            return Result.Failure(VendorOrderErrors.InvalidTransition);
        }

        Status = next.Value;
        UpdatedAtUtc = now;
        return Result.Success();
    }
}
