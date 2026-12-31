using OrderPro.BuildingBlocks.Infrastructure.Data;
using OrderPro.Modules.Finance.Domain.Invoices;
using OrderPro.Modules.Finance.Domain.Invoices.InvoiceLines;
using OrderPro.Modules.Finance.Infrastructure.Database;

namespace OrderPro.Modules.Finance.Infrastructure.Invoices;

internal sealed class InvoiceRepository(CommandRepositoryContext<FinanceDbContext> session)
    : GenericCommandRepository<Invoice, Guid, FinanceDbContext>(session), IInvoiceCommandRepository
{
    public async Task<Invoice?> GetWithLinesAsync(Guid id, CancellationToken cancellationToken = default) =>
        await LoadWithAsync(x => x.Id == id, x => x.Lines, cancellationToken);

    public async Task<Invoice?> GetByOrderIdAsync(Guid orderId, CancellationToken cancellationToken = default) =>
        await FirstRelatedAsync<Invoice>(x => x.OrderId == orderId, cancellationToken);

    public void InsertLine(InvoiceLine line) => AddRelated(line);


    public void SetOriginalRowVersion(Invoice invoice, byte[] rowVersion) =>
        SetOriginalValue(invoice, x => x.RowVersion, rowVersion);
}
