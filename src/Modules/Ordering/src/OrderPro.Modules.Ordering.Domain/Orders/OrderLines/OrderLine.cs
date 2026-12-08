
using OrderPro.Modules.Ordering.Domain.Orders;

namespace OrderPro.Modules.Ordering.Domain.Orders.OrderLines;

public sealed class OrderLine : AggregateRoot
{
    private OrderLine()
    {
    }
    private OrderLine(
            Guid id,
            Guid orderId,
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
            string normalizedPricingSource,
            string? pricingReference,
            string? productNameSnapshot,
            string? productSkuSnapshot,
            string? unitSnapshot,
            string? vendorNameSnapshot,
            long discountMinorUnits,
            decimal taxPercent,
            long taxMinorUnits) : base(id)
    {
        OrderId = orderId;
        ProductId = productId;
        VendorProductId = vendorProductId;
        VendorBranchId = vendorBranchId;
        PriceId = priceId;
        Quantity = quantity;
        UnitPriceMinorUnits = unitPriceMinorUnits;
        UnitCostMinorUnits = unitCostMinorUnits;
        PricingSource = normalizedPricingSource;
        PricingReference = (pricingReference ?? string.Empty).Trim();
        ProductNameSnapshot = (productNameSnapshot ?? string.Empty).Trim();
        ProductSkuSnapshot = (productSkuSnapshot ?? string.Empty).Trim();
        UnitSnapshot = (unitSnapshot ?? string.Empty).Trim();
        VendorNameSnapshot = (vendorNameSnapshot ?? string.Empty).Trim();
        DiscountMinorUnits = discountMinorUnits;
        TaxPercent = taxPercent;
        TaxMinorUnits = taxMinorUnits;
        Currency = currency.Trim().ToUpperInvariant();
        PricedAtUtc = pricedAtUtc;
        PriceValidFromUtc = validFromUtc;
        PriceValidUntilUtc = validUntilUtc;
    }
    public Guid OrderId { get; private set; }
    public Guid ProductId { get; private set; }
    public Guid VendorProductId { get; private set; }
    public Guid? VendorBranchId { get; private set; }
    public Guid PriceId { get; private set; }
    public int Quantity { get; private set; }
    public long UnitPriceMinorUnits { get; private set; }
    public long TotalPriceMinorUnits => checked(UnitPriceMinorUnits * Quantity);
    public long UnitCostMinorUnits { get; private set; }
    public string PricingSource { get; private set; } = null!;
    public string PricingReference { get; private set; } = null!;
    public string ProductNameSnapshot { get; private set; } = null!;
    public string ProductSkuSnapshot { get; private set; } = null!;
    public string UnitSnapshot { get; private set; } = null!;
    public string VendorNameSnapshot { get; private set; } = null!;
    public long DiscountMinorUnits { get; private set; }
    public decimal TaxPercent { get; private set; }
    public long TaxMinorUnits { get; private set; }
    public string Currency { get; private set; } = null!;
    public DateTime PricedAtUtc { get; private set; }
    public DateTime PriceValidFromUtc { get; private set; }
    public DateTime? PriceValidUntilUtc { get; private set; }
    public int FulfilledQuantity { get; private set; }
    public int BackorderedQuantity { get; private set; }
    public int DamagedQuantity { get; private set; }

    public Order Order { get; private set; } = null!;

    internal static Result<OrderLine> Create(
        Guid orderId,
        Guid productId,
        Guid vendorProductId,
        Guid priceId,
        int quantity,
        long unitPriceMinorUnits,
        string currency,
        DateTime pricedAtUtc,
        DateTime validFromUtc,
        DateTime? validUntilUtc,
        Guid? vendorBranchId = null,
        long unitCostMinorUnits = 0,
        string? pricingSource = null,
        string? pricingReference = null,
        string? productNameSnapshot = null,
        string? productSkuSnapshot = null,
        string? unitSnapshot = null,
        string? vendorNameSnapshot = null,
        long discountMinorUnits = 0,
        decimal taxPercent = 0,
        long taxMinorUnits = 0)
    {
        string normalizedPricingSource = (pricingSource ?? string.Empty).Trim();
        bool usesCatalogBasePrice = string.Equals(
            normalizedPricingSource,
            "base_price",
            StringComparison.OrdinalIgnoreCase);
        bool isVolumeGift = string.Equals(
            normalizedPricingSource,
            "volume_gift",
            StringComparison.OrdinalIgnoreCase);

        if (productId == Guid.Empty
            || vendorProductId == Guid.Empty
            || priceId == Guid.Empty && !usesCatalogBasePrice && !isVolumeGift)
        {
            return Result.Failure<OrderLine>(OrderErrors.LineIdentifiersRequired);
        }

        if (quantity <= 0)
        {
            return Result.Failure<OrderLine>(OrderErrors.QuantityMustBePositive);
        }

        if (unitPriceMinorUnits < 0)
        {
            return Result.Failure<OrderLine>(OrderErrors.NegativePrice);
        }

        if (pricedAtUtc < validFromUtc || validUntilUtc.HasValue && pricedAtUtc >= validUntilUtc.Value)
        {
            return Result.Failure<OrderLine>(OrderErrors.PriceSnapshotNotEffective);
        }

        return new OrderLine(
            Guid.NewGuid(),
            orderId,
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
            normalizedPricingSource,
            pricingReference,
            productNameSnapshot,
            productSkuSnapshot,
            unitSnapshot,
            vendorNameSnapshot,
            discountMinorUnits,
            taxPercent,
            taxMinorUnits);
    }

    public Result RecordFulfillment(int delivered, int customerDamaged, int backordered)
    {
        if (delivered < 0 || customerDamaged < 0 || backordered < 0
            || delivered + backordered != Quantity
            || customerDamaged > delivered)
        {
            return Result.Failure(OrderErrors.FulfillmentInconsistent);
        }

        int fulfilled = delivered - customerDamaged;
        if (FulfilledQuantity + BackorderedQuantity + DamagedQuantity > 0
            && (FulfilledQuantity != fulfilled || BackorderedQuantity != backordered || DamagedQuantity != customerDamaged))
        {
            return Result.Failure(OrderErrors.FulfillmentAlreadyRecorded);
        }

        FulfilledQuantity = fulfilled;
        BackorderedQuantity = backordered;
        DamagedQuantity = customerDamaged;
        return Result.Success();
    }
}
