using OrderPro.BuildingBlocks.Application.Idempotency;
using OrderPro.Modules.Finance.Application.Abstractions.Data;
using OrderPro.Modules.Finance.Domain.CreditNotes;
using OrderPro.Modules.Finance.Domain.Invoices;

namespace OrderPro.Modules.Finance.Application.Abstractions.Idempotency;

internal sealed class FinanceIdempotencyPolicy : IIdempotencyPolicy<FinanceWriteModule>
{
    public Error KeyRequired => InvoiceErrors.InvalidIdempotencyKey;

    public Error Conflict(string operationName) => operationName == "void_invoice"
        ? InvoiceErrors.IdempotencyConflict
        : CreditNoteErrors.IdempotencyConflict;

    public IdempotencyIdentity CreateIdentity(string operationName, string key) => new(operationName, "global", key);
}
