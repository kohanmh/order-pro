using OrderPro.Modules.Finance.Domain.Invoices.InvoiceLines;

namespace OrderPro.Modules.Finance.Domain.Invoices;

public interface IInvoiceRepository
{
    Task<Invoice?> GetAsync(Guid id, CancellationToken cancellationToken = default);

    Task<Invoice?> GetWithLinesAsync(Guid id, CancellationToken cancellationToken = default);

    Task<Invoice?> GetByOrderIdAsync(Guid orderId, CancellationToken cancellationToken = default);

    void Insert(Invoice invoice);

    void InsertLine(InvoiceLine line);

    void Delete(Invoice invoice);

    void SetOriginalRowVersion(Invoice invoice, byte[] rowVersion);
}
