using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Finance.Domain.Invoices;

public sealed class PaymentEntry : Entity
{
    private PaymentEntry()
    {
    }

    public Guid Id { get; private set; }
    public Guid InvoiceId { get; private set; }
    public Guid? ParentPaymentId { get; private set; }
    public PaymentEntryType Type { get; private set; }
    public long AmountMinorUnits { get; private set; }
    public string Method { get; private set; } = string.Empty;
    public string Reference { get; private set; } = string.Empty;
    public string IdempotencyKey { get; private set; } = string.Empty;
    public DateTime OccurredAtUtc { get; private set; }
    public string RequestFingerprint { get; private set; } = string.Empty;

    public Invoice Invoice { get; private set; } = null!;

    public static Result<PaymentEntry> Record(
        Guid invoiceId,
        Guid? parentPaymentId,
        PaymentEntryType type,
        long amount,
        string method,
        string reference,
        string idempotencyKey,
        DateTime occurredAtUtc,
        string fingerprint)
    {
        bool amountValid = type == PaymentEntryType.InvoiceIssued ? amount >= 0 : amount > 0;
        if (invoiceId == Guid.Empty || !amountValid)
        {
            return Result.Failure<PaymentEntry>(InvoiceErrors.InvalidPaymentEntry);
        }

        Result<string> key = FinanceText.Required(idempotencyKey, 160, InvoiceErrors.InvalidIdempotencyKey);
        if (key.IsFailure)
        {
            return Result.Failure<PaymentEntry>(key.Error);
        }

        return new PaymentEntry
        {
            Id = Guid.NewGuid(),
            InvoiceId = invoiceId,
            ParentPaymentId = parentPaymentId,
            Type = type,
            AmountMinorUnits = amount,
            Method = (method ?? string.Empty).Trim(),
            Reference = (reference ?? string.Empty).Trim(),
            IdempotencyKey = key.Value,
            OccurredAtUtc = occurredAtUtc,
            RequestFingerprint = (fingerprint ?? string.Empty).Trim()
        };
    }
}
