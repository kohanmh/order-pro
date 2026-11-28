
using OrderPro.Modules.Finance.Domain.CreditNotes;
namespace OrderPro.Modules.Finance.Domain.CreditNotes.CreditNoteLines;

public sealed class CreditNoteLine : Entity
{
    private CreditNoteLine()
    {
    }

    private CreditNoteLine(
        Guid id,
        Guid creditNoteId,
        Guid productId,
        int quantity,
        long unitPriceMinorUnits,
        long discountMinorUnits,
        decimal taxPercent,
        long taxMinorUnits)
        : base(id)
    {
        CreditNoteId = creditNoteId;
        ProductId = productId;
        Quantity = quantity;
        UnitPriceMinorUnits = unitPriceMinorUnits;
        DiscountMinorUnits = discountMinorUnits;
        TaxPercent = taxPercent;
        TaxMinorUnits = taxMinorUnits;
    }

    public Guid CreditNoteId { get; private set; }
    public Guid ProductId { get; private set; }
    public int Quantity { get; private set; }
    public long UnitPriceMinorUnits { get; private set; }
    public long DiscountMinorUnits { get; private set; }
    public decimal TaxPercent { get; private set; }
    public long TaxMinorUnits { get; private set; }

    public CreditNote CreditNote { get; private set; } = null!;
    public long NetMinorUnits => (long)Quantity * UnitPriceMinorUnits - DiscountMinorUnits + TaxMinorUnits;

    public static Result<CreditNoteLine> Create(
        Guid creditNoteId,
        Guid productId,
        int quantity,
        long unitPrice,
        long discount,
        decimal taxPercent,
        long tax)
    {
        if (quantity <= 0 || unitPrice < 0 || discount < 0 || taxPercent < 0 || tax < 0)
        {
            return Result.Failure<CreditNoteLine>(CreditNoteErrors.InvalidLine);
        }

        return new CreditNoteLine(
            Guid.NewGuid(),
            creditNoteId,
            productId,
            quantity,
            unitPrice,
            discount,
            taxPercent,
            tax);
    }
}
