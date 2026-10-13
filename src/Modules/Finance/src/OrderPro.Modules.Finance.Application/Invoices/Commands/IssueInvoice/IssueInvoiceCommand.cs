using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Finance.Application.Invoices.Commands.IssueInvoice;

public sealed record IssueInvoiceCommand(
    Guid CustomerId,
    Guid OrderId,
    string Currency,
    IReadOnlyList<IssueInvoiceLine> Lines,
    string IdempotencyKey,
    string CustomerNameSnapshot = "",
    string StoreNameSnapshot = "",
    string VendorNameSnapshot = "",
    string CustomerNationalCodeSnapshot = "",
    string CustomerEconomicCodeSnapshot = "",
    string CustomerAddressSnapshot = "",
    string CustomerPostalCodeSnapshot = "",
    string StoreAddressSnapshot = "",
    DateOnly? DueDate = null) : ICommand<InvoiceOperationResponse>;
