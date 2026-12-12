namespace OrderPro.Modules.Finance.Application.CreditNotes.Commands.IssueCreditNote;

public sealed record IssueCreditNoteLine(Guid ProductId, int Quantity);

public sealed record IssueCreditNoteCommand(
    Guid InvoiceId,
    Guid ReturnRequestId,
    string Reason,
    IReadOnlyList<IssueCreditNoteLine> Lines,
    string IdempotencyKey,
    Guid ActorId = default,
    bool CanReadFinance = true) : ICommand<CreditNoteResponse>;
