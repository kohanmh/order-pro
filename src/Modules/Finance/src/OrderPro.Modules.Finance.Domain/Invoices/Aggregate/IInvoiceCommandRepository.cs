using OrderPro.Modules.Finance.Domain.Invoices.InvoiceLines;

namespace OrderPro.Modules.Finance.Domain.Invoices;

public interface IInvoiceCommandRepository : IGenericCommandRepository<Invoice, Guid>
{
    Task<Invoice?> GetWithLinesAsync(Guid id, CancellationToken cancellationToken = default);

    Task<Invoice?> GetByOrderIdAsync(Guid orderId, CancellationToken cancellationToken = default);

    void InsertLine(InvoiceLine line);

    void SetOriginalRowVersion(Invoice invoice, byte[] rowVersion);
}
