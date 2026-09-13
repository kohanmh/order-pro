using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Finance.Domain.Invoices;

public sealed class Invoice : Entity
{
    private Invoice() { }
    private Invoice(Guid id, Guid customer, Guid order, DateTime issued)
    {
        Id = id;
        CustomerId = customer;
        OrderId = order;
        IssuedAtUtc = issued;
        DocumentType = InvoiceDocumentType.Final;
        DocumentStatus = InvoiceDocumentStatus.Issued;
    }
    public Guid Id { get; private set; }
    public Guid CustomerId { get; private set; }
    public Guid OrderId { get; private set; }
    public DateTime IssuedAtUtc { get; private set; }
    public DateOnly? DueDate { get; private set; }
    public long PaidMinorUnits { get; private set; }
    public long ReversedMinorUnits { get; private set; }
    public InvoiceDocumentType DocumentType { get; private set; }
    public InvoiceDocumentStatus DocumentStatus { get; private set; }

    public static Invoice Create(Guid id, Guid customer, Guid order, DateTime issued) =>
        new(id, customer, order, issued);
}
