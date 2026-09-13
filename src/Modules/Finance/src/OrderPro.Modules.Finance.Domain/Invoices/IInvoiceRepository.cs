namespace OrderPro.Modules.Finance.Domain.Invoices;

public interface IInvoiceRepository
{
    Task<Invoice?> GetAsync(Guid id, CancellationToken cancellationToken = default);
    void Insert(Invoice invoice);
    void Delete(Invoice invoice);
}