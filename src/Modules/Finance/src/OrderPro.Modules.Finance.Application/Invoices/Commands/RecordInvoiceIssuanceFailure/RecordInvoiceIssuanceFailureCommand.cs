namespace OrderPro.Modules.Finance.Application.Invoices.Commands.RecordInvoiceIssuanceFailure;

public sealed record RecordInvoiceIssuanceFailureCommand(
    Guid OrderId,
    string Reason) : ICommand;
