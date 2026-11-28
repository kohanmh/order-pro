namespace OrderPro.Modules.Finance.Domain.Invoices.PaymentEntries;

public interface IPaymentEntryRepository
{
    Task<PaymentEntry?> GetAsync(Guid id, CancellationToken cancellationToken = default);

    Task<PaymentEntry?> GetByIdempotencyKeyAsync(string idempotencyKey, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<PaymentEntry>> GetByInvoiceIdAsync(Guid invoiceId, CancellationToken cancellationToken = default);

    Task<long> GetReversedTotalAsync(Guid paymentId, CancellationToken cancellationToken = default);

    void Insert(PaymentEntry entry);
}
