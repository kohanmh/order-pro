
using OrderPro.Modules.Finance.Domain.Invoices;
namespace OrderPro.Modules.Finance.Domain.Invoices.InvoiceLines;

public sealed class InvoiceLine : Entity
{
    private InvoiceLine()
    {
    }
    private InvoiceLine(
            Guid id,
            Guid invoiceId,
            Guid productId,
            Guid? sourceOrderItemId,
            string productNameSnapshot,
            string productSkuSnapshot,
            string unitSnapshot,
            string vendorNameSnapshot,
            int quantity,
            long unitPriceMinorUnits,
            long unitCostMinorUnits,
            long discountMinorUnits,
            decimal taxPercent,
            long taxMinorUnits,
            string pricingSource,
            string pricingReference) : base(id)
    {
        InvoiceId = invoiceId;
        ProductId = productId;
        SourceOrderItemId = sourceOrderItemId;
        ProductNameSnapshot = productNameSnapshot;
        ProductSkuSnapshot = productSkuSnapshot;
        UnitSnapshot = unitSnapshot;
        VendorNameSnapshot = vendorNameSnapshot;
        Quantity = quantity;
        UnitPriceMinorUnits = unitPriceMinorUnits;
        UnitCostMinorUnits = unitCostMinorUnits;
        DiscountMinorUnits = discountMinorUnits;
        TaxPercent = taxPercent;
        TaxMinorUnits = taxMinorUnits;
        PricingSource = pricingSource;
        PricingReference = pricingReference;
    }
    public Guid InvoiceId { get; private set; }
    public Guid? SourceOrderItemId { get; private set; }
    public Guid ProductId { get; private set; }
    public int Quantity { get; private set; }
    public long UnitPriceMinorUnits { get; private set; }
    public long UnitCostMinorUnits { get; private set; }
    public long DiscountMinorUnits { get; private set; }
    public decimal TaxPercent { get; private set; }
    public long TaxMinorUnits { get; private set; }
    public string PricingSource { get; private set; } = string.Empty;
    public string PricingReference { get; private set; } = string.Empty;
    public string ProductNameSnapshot { get; private set; } = string.Empty;
    public string ProductSkuSnapshot { get; private set; } = string.Empty;
    public string UnitSnapshot { get; private set; } = string.Empty;
    public string VendorNameSnapshot { get; private set; } = string.Empty;

    public Invoice Invoice { get; private set; } = null!;
    public long TotalMinorUnits => Quantity * UnitPriceMinorUnits;
    public long NetMinorUnits => TotalMinorUnits - DiscountMinorUnits + TaxMinorUnits;

    public static Result<InvoiceLine> Create(
        Guid invoiceId,
        Guid productId,
        Guid? sourceOrderItemId,
        string productNameSnapshot,
        string productSkuSnapshot,
        string unitSnapshot,
        string vendorNameSnapshot,
        int quantity,
        long unitPriceMinorUnits,
        long unitCostMinorUnits = 0,
        long discountMinorUnits = 0,
        decimal taxPercent = 0,
        long taxMinorUnits = 0,
        string pricingSource = "",
        string pricingReference = "")
    {
        long total = (long)quantity * unitPriceMinorUnits;
        if (quantity <= 0
            || unitPriceMinorUnits < 0
            || unitCostMinorUnits < 0
            || discountMinorUnits < 0
            || discountMinorUnits > total
            || taxPercent is < 0 or > 100
            || taxMinorUnits < 0)
        {
            return Result.Failure<InvoiceLine>(InvoiceErrors.InvalidLine);
        }

        return new InvoiceLine(
            Guid.NewGuid(),
            invoiceId,
            productId,
            sourceOrderItemId,
            productNameSnapshot,
            productSkuSnapshot,
            unitSnapshot,
            vendorNameSnapshot,
            quantity,
            unitPriceMinorUnits,
            unitCostMinorUnits,
            discountMinorUnits,
            taxPercent,
            taxMinorUnits,
            pricingSource,
            pricingReference);
    }
}
