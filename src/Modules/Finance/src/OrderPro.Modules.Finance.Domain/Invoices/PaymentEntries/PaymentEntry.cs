
using OrderPro.Modules.Finance.Domain;
using OrderPro.Modules.Finance.Domain.Invoices;
namespace OrderPro.Modules.Finance.Domain.Invoices.PaymentEntries;

public sealed class PaymentEntry : Entity
{
    private PaymentEntry()
    {
    }

    private PaymentEntry(
        Guid id,
        Guid invoiceId,
        Guid? parentPaymentId,
        PaymentEntryType type,
        long amountMinorUnits,
        string method,
        string reference,
        string idempotencyKey,
        DateTime occurredAtUtc,
        string requestFingerprint)
        : base(id)
    {
        InvoiceId = invoiceId;
        ParentPaymentId = parentPaymentId;
        Type = type;
        AmountMinorUnits = amountMinorUnits;
        Method = method;
        Reference = reference;
        IdempotencyKey = idempotencyKey;
        OccurredAtUtc = occurredAtUtc;
        RequestFingerprint = requestFingerprint;
    }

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

        return new PaymentEntry(
            Guid.NewGuid(),
            invoiceId,
            parentPaymentId,
            type,
            amount,
            (method ?? string.Empty).Trim(),
            (reference ?? string.Empty).Trim(),
            key.Value,
            occurredAtUtc,
            (fingerprint ?? string.Empty).Trim());
    }
}
