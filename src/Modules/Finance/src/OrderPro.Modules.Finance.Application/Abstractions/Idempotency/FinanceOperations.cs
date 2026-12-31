using OrderPro.BuildingBlocks.Application.Idempotency;
using OrderPro.Modules.Finance.Application.Abstractions.Data;
using OrderPro.Modules.Finance.Application.CreditNotes.Commands.IssueCreditNote;
using OrderPro.Modules.Finance.Application.CreditNotes.Commands.VoidCreditNote;
using OrderPro.Modules.Finance.Application.Invoices.Commands.VoidInvoice;

namespace OrderPro.Modules.Finance.Application.Abstractions.Idempotency;

internal static class FinanceOperations
{
    internal static string LegacyPaymentKey(string reference) =>
        string.IsNullOrWhiteSpace(reference) ? string.Empty :
            "legacy-payment:" + BusinessIdempotencyFingerprint.ComputeLegacyDelimitedV1(false, null, reference);

    internal static IdempotencyExecution<FinanceWriteModule, Result<Guid>> IssueCreditNote(IssueCreditNoteCommand request, IssueCreditNoteLine[] requested) =>
        Resource("issue_credit_note", request.IdempotencyKey, BusinessIdempotencyFingerprint.UpgradeJsonValue(new
        {
            invoiceId = request.InvoiceId,
            request.ReturnRequestId,
            Reason = request.Reason.Trim(),
            Lines = requested
        }));

    internal static IdempotencyExecution<FinanceWriteModule, Result<Guid>> VoidCreditNote(VoidCreditNoteCommand request) =>
        Resource("void_credit_note", request.IdempotencyKey, BusinessIdempotencyFingerprint.UpgradeJsonValue(new
        {
            id = request.CreditNoteId,
            Reason = request.Reason.Trim(),
            request.RowVersion
        }));

    internal static IdempotencyExecution<FinanceWriteModule, Result<Guid>> VoidInvoice(VoidInvoiceCommand request) =>
        Resource("void_invoice", request.IdempotencyKey, BusinessIdempotencyFingerprint.UpgradeJsonValue(new
        {
            id = request.InvoiceId,
            Reason = request.Reason.Trim(),
            request.RowVersion
        }));

    private static IdempotencyExecution<FinanceWriteModule, Result<Guid>> Resource(string name, string key, VersionedBusinessFingerprint fingerprint) =>
        IdempotencyExecution<FinanceWriteModule>.Resource(new(name, key, fingerprint));
}
