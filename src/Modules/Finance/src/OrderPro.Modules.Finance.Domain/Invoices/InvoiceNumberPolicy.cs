using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Finance.Domain.Invoices;

public static class InvoiceNumberPolicy
{
    public static Result<string> Generate(InvoiceDocumentType type, Guid invoiceId, DateTime issuedAt)
    {
        if (invoiceId == Guid.Empty)
        {
            return Result.Failure<string>(InvoiceErrors.IdentifiersRequired);
        }

        string prefix = Prefix(type);
        return $"{prefix}-{issuedAt:yyyyMMdd}-{invoiceId:N}".ToUpperInvariant();
    }

    private static string Prefix(InvoiceDocumentType type)
    {
        if (type == InvoiceDocumentType.Proforma)
        {
            return "PF";
        }

        if (type == InvoiceDocumentType.Return)
        {
            return "CN";
        }

        return "INV";
    }
}
