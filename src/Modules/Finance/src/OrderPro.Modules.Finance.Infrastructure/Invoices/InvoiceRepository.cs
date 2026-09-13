using OrderPro.Modules.Finance.Domain.Invoices;
using OrderPro.Modules.Finance.Infrastructure.Database;

namespace OrderPro.Modules.Finance.Infrastructure.Invoices;

internal sealed class InvoiceRepository(FinanceDbContext context) : IInvoiceRepository
{
    public async Task<Invoice?> GetAsync(Guid id, CancellationToken cancellationToken = default) =>
        await context.Invoices.FindAsync([id], cancellationToken);

    public void Insert(Invoice invoice) => context.Invoices.Add(invoice);

    public void Delete(Invoice invoice) => context.Invoices.Remove(invoice);
}