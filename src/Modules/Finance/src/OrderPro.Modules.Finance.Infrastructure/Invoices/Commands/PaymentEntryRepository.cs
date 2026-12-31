using OrderPro.BuildingBlocks.Infrastructure.Data;
using OrderPro.Modules.Finance.Domain.Invoices.PaymentEntries;
using OrderPro.Modules.Finance.Infrastructure.Database;

namespace OrderPro.Modules.Finance.Infrastructure.Finance;

internal sealed class PaymentEntryRepository(CommandRepositoryContext<FinanceDbContext> session)
    : GenericCommandRepository<PaymentEntry, Guid, FinanceDbContext>(session), IPaymentEntryCommandRepository
{
    public async Task<PaymentEntry?> GetByIdempotencyKeyAsync(
        string idempotencyKey,
        CancellationToken cancellationToken = default) =>
        await FirstRelatedAsync<PaymentEntry>(x => x.IdempotencyKey == idempotencyKey, cancellationToken);

    public async Task<IReadOnlyList<PaymentEntry>> GetByInvoiceIdAsync(
        Guid invoiceId,
        CancellationToken cancellationToken = default) =>
        await LoadRelatedAsync<PaymentEntry>(x => x.InvoiceId == invoiceId, cancellationToken);

    public Task<long> GetReversedTotalAsync(Guid paymentId, CancellationToken cancellationToken = default) =>
        SumInt64WhereAsync(x => x.ParentPaymentId == paymentId && x.Type == PaymentEntryType.Reversal,
            x => x.AmountMinorUnits, cancellationToken);

}
