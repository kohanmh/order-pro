namespace OrderPro.Modules.Finance.Domain.Invoices.PaymentEntries;

public interface IPaymentEntryCommandRepository : IGenericCommandRepository<PaymentEntry, Guid>
{
    Task<PaymentEntry?> GetByIdempotencyKeyAsync(string idempotencyKey, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<PaymentEntry>> GetByInvoiceIdAsync(Guid invoiceId, CancellationToken cancellationToken = default);

    Task<long> GetReversedTotalAsync(Guid paymentId, CancellationToken cancellationToken = default);

}
