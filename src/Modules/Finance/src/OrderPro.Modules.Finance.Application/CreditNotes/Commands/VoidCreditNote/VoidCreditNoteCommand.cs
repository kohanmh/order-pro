namespace OrderPro.Modules.Finance.Application.CreditNotes.Commands.VoidCreditNote;

public sealed record VoidCreditNoteCommand(
    Guid CreditNoteId,
    Guid ActorId,
    string Reason,
    string RowVersion,
    string IdempotencyKey) : ICommand<CreditNoteResponse>;
