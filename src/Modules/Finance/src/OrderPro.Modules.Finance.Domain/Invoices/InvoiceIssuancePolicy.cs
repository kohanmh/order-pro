namespace OrderPro.Modules.Finance.Domain.Invoices;

public static class InvoiceIssuancePolicy
{
    public static bool CustomerMatchesOrder(Guid invoiceCustomerId, Guid orderCustomerId) =>
        invoiceCustomerId != Guid.Empty && invoiceCustomerId == orderCustomerId;

    public static bool PaymentMethodSelectable(bool isActive, bool editingHistoricalPayment) =>
        isActive || editingHistoricalPayment;

    public static bool TotalsMatch(long subtotal, long discount, long tax, long total, long lineNet) =>
        subtotal >= 0 && discount >= 0 && tax >= 0 && total == subtotal - discount + tax && total == lineNet;

    public static bool ReturnIsFinanciallyEligible(string status, IEnumerable<string> resolutions) =>
        status.Equals("received", StringComparison.OrdinalIgnoreCase)
        && resolutions.Any(x => x.Equals("credit", StringComparison.OrdinalIgnoreCase));

    public static long CreditLineNet(int quantity, long unitPrice, long discount, long tax) =>
        (long)quantity * unitPrice - discount + tax;

    public static long ProportionalAmount(long originalAmount, int creditQuantity, int originalQuantity)
    {
        if (originalAmount <= 0 || creditQuantity <= 0 || originalQuantity <= 0)
        {
            return 0;
        }

        return (long)Math.Round(
            (decimal)originalAmount * creditQuantity / originalQuantity,
            MidpointRounding.AwayFromZero);
    }

    public static (long Discount, long Tax) AllocateCreditAmounts(
        int quantity,
        int originalQuantity,
        int remainingQuantity,
        long remainingDiscount,
        long remainingTax,
        long originalDiscount,
        long originalTax)
    {
        if (quantity <= 0 || originalQuantity <= 0 || quantity > remainingQuantity)
        {
            return (0, 0);
        }

        if (quantity == remainingQuantity)
        {
            return (Math.Max(0, remainingDiscount), Math.Max(0, remainingTax));
        }

        long discount = Math.Min(remainingDiscount, ProportionalAmount(originalDiscount, quantity, originalQuantity));
        long tax = Math.Min(remainingTax, ProportionalAmount(originalTax, quantity, originalQuantity));
        return (Math.Max(0, discount), Math.Max(0, tax));
    }

    public static bool CumulativeQuantityFits(int originalQuantity, int alreadyCreditedQuantity, int requestedQuantity) =>
        originalQuantity >= 0
        && alreadyCreditedQuantity >= 0
        && requestedQuantity > 0
        && alreadyCreditedQuantity + requestedQuantity <= originalQuantity;
}
