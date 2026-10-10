namespace OrderPro.Modules.Finance.Application.Invoices.Commands.IssueInvoice;

public sealed record IssueInvoiceLine(
    Guid ProductId,
    int Quantity,
    long UnitPriceMinorUnits,
    Guid? SourceOrderItemId = null,
    long DiscountMinorUnits = 0,
    decimal TaxPercent = 0,
    long TaxMinorUnits = 0,
    string ProductNameSnapshot = "",
    string ProductSkuSnapshot = "",
    string UnitSnapshot = "",
    string VendorNameSnapshot = "",
    long UnitCostMinorUnits = 0,
    string PricingSource = "",
    string PricingReference = "");
