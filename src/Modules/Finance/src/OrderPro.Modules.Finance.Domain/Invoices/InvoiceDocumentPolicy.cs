using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Finance.Domain.Invoices;

public static class InvoiceDocumentPolicy
{
    public static Result<InvoiceDocumentStatus> Recompute(long invoiceTotalMinorUnits, long activeCreditMinorUnits)
    {
        if (invoiceTotalMinorUnits < 0 || activeCreditMinorUnits < 0 || activeCreditMinorUnits > invoiceTotalMinorUnits)
        {
            return Result.Failure<InvoiceDocumentStatus>(InvoiceErrors.InvalidDocumentStatus);
        }

        if (activeCreditMinorUnits == 0)
        {
            return InvoiceDocumentStatus.Issued;
        }

        return activeCreditMinorUnits == invoiceTotalMinorUnits
            ? InvoiceDocumentStatus.Credited
            : InvoiceDocumentStatus.PartiallyCredited;
    }

    public static bool CanIssueCancellationCredit(long activeCreditMinorUnits) => activeCreditMinorUnits == 0;
}
