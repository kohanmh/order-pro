using OrderPro.Modules.Finance.Domain.Invoices;
using OrderPro.Modules.Finance.Domain.Invoices.InvoiceLines;
using Microsoft.EntityFrameworkCore;
using OrderPro.Modules.Finance.Infrastructure.Database;

namespace OrderPro.Modules.Finance.Infrastructure.Invoices;

internal sealed class InvoiceRepository(FinanceDbContext context) : IInvoiceRepository
{
    public async Task<Invoice?> GetAsync(Guid id, CancellationToken cancellationToken = default) =>
        await context.Invoices.FirstOrDefaultAsync(x => x.Id == id, cancellationToken);

    public async Task<Invoice?> GetWithLinesAsync(Guid id, CancellationToken cancellationToken = default) =>
        await context.Invoices.Include(x => x.Lines).FirstOrDefaultAsync(x => x.Id == id, cancellationToken);

    public async Task<Invoice?> GetByOrderIdAsync(Guid orderId, CancellationToken cancellationToken = default) =>
        await context.Invoices.FirstOrDefaultAsync(x => x.OrderId == orderId, cancellationToken);

    public void Insert(Invoice invoice) => context.Invoices.Add(invoice);

    public void InsertLine(InvoiceLine line) => context.InvoiceLines.Add(line);

    public void Delete(Invoice invoice) => context.Invoices.Remove(invoice);

    public void SetOriginalRowVersion(Invoice invoice, byte[] rowVersion) =>
        context.Entry(invoice).Property(x => x.RowVersion).OriginalValue = rowVersion;
}
