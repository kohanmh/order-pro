using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Finance.Domain.Invoices;

public static class InvoicePaymentStatusPolicy
{
    public static Result<InvoiceStatus> Compute(long total, long netPaid, long reversed, DateOnly? dueDate, DateOnly today)
    {
        if (total < 0 || netPaid < 0 || netPaid > total || reversed < 0)
        {
            return Result.Failure<InvoiceStatus>(InvoiceErrors.InvalidStatus);
        }

        if (reversed > 0)
        {
            return netPaid == 0 ? InvoiceStatus.Refunded : InvoiceStatus.PartiallyRefunded;
        }

        if (netPaid >= total && total > 0)
        {
            return InvoiceStatus.Paid;
        }

        if (netPaid > 0)
        {
            return InvoiceStatus.PartiallyPaid;
        }

        return dueDate.HasValue && dueDate.Value < today ? InvoiceStatus.Overdue : InvoiceStatus.Unpaid;
    }

    public static string WireName(InvoiceStatus status) =>
        status switch
        {
            InvoiceStatus.PartiallyPaid => "partial",
            InvoiceStatus.PartiallyRefunded => "partially_refunded",
            _ => status.ToString().ToLowerInvariant()
        };
}
