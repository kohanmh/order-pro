using OrderPro.Modules.Finance.Domain.CreditAccounts;
using OrderPro.Modules.Finance.Domain.CreditLedgers;
using OrderPro.Modules.Finance.Domain.CreditNotes;
using OrderPro.Modules.Finance.Domain.CreditNotes.CreditNoteLines;
using OrderPro.Modules.Finance.Domain.CreditReservations;
using OrderPro.Modules.Finance.Domain.FinanceMutationReceipts;
using OrderPro.Modules.Finance.Domain.Invoices.PaymentEntries;
using OrderPro.Modules.Finance.Domain.ReconciliationRuns;
using OrderPro.Modules.Finance.Domain.ReconciliationRuns.ReconciliationIssues;
using OrderPro.Modules.Finance.Domain.WalletLedgers;
using OrderPro.Modules.Finance.Domain.Wallets;
using OrderPro.Modules.Finance.Domain.WalletTopUpRequests;
using OrderPro.Modules.Finance.Domain.WalletTransactions;
using Microsoft.EntityFrameworkCore;
using OrderPro.Modules.Finance.Infrastructure.Database;

namespace OrderPro.Modules.Finance.Infrastructure.Finance;

internal sealed class CreditAccountRepository(FinanceDbContext context) : ICreditAccountRepository
{
    public async Task<CreditAccount?> GetAsync(Guid id, CancellationToken cancellationToken = default) =>
        await context.CreditAccounts.FirstOrDefaultAsync(x => x.Id == id, cancellationToken);

    public async Task<CreditAccount?> GetByCustomerIdAsync(
        Guid customerId,
        CancellationToken cancellationToken = default) =>
        await context.CreditAccounts.FirstOrDefaultAsync(x => x.CustomerId == customerId, cancellationToken);

    public void Insert(CreditAccount account) => context.CreditAccounts.Add(account);

    public void SetOriginalRowVersion(CreditAccount account, byte[] rowVersion) =>
        context.Entry(account).Property(x => x.RowVersion).OriginalValue = rowVersion;
}

internal sealed class CreditReservationRepository(FinanceDbContext context) : ICreditReservationRepository
{
    public async Task<CreditReservation?> GetAsync(Guid id, CancellationToken cancellationToken = default) =>
        await context.CreditReservations.FirstOrDefaultAsync(x => x.Id == id, cancellationToken);

    public void Insert(CreditReservation reservation) => context.CreditReservations.Add(reservation);
}

internal sealed class CreditLedgerRepository(FinanceDbContext context) : ICreditLedgerRepository
{
    public async Task<CreditLedger?> GetByIdempotencyKeyAsync(
        string idempotencyKey,
        CancellationToken cancellationToken = default) =>
        await context.CreditLedgers.FirstOrDefaultAsync(x => x.IdempotencyKey == idempotencyKey, cancellationToken);

    public void Insert(CreditLedger ledger) => context.CreditLedgers.Add(ledger);
}

internal sealed class WalletRepository(FinanceDbContext context) : IWalletRepository
{
    public async Task<Wallet?> GetAsync(Guid id, CancellationToken cancellationToken = default) =>
        await context.Wallets.FirstOrDefaultAsync(x => x.Id == id, cancellationToken);

    public async Task<Wallet?> GetByCustomerIdAsync(Guid customerId, CancellationToken cancellationToken = default) =>
        await context.Wallets.FirstOrDefaultAsync(x => x.CustomerId == customerId, cancellationToken);

    public Task<Wallet?> LockByCustomerIdAsync(Guid customerId, CancellationToken cancellationToken = default) =>
        context.Wallets
            .FromSql($"SELECT * FROM [finance].[Wallets] WITH (UPDLOCK, HOLDLOCK) WHERE [CustomerId] = {customerId}")
            .SingleOrDefaultAsync(cancellationToken);

    public void Insert(Wallet wallet) => context.Wallets.Add(wallet);

    public void SetOriginalRowVersion(Wallet wallet, byte[] rowVersion) =>
        context.Entry(wallet).Property(x => x.RowVersion).OriginalValue = rowVersion;
}

internal sealed class WalletLedgerRepository(FinanceDbContext context) : IWalletLedgerRepository
{
    public async Task<WalletLedger?> GetByIdempotencyKeyAsync(
        string idempotencyKey,
        CancellationToken cancellationToken = default) =>
        await context.WalletLedgers.FirstOrDefaultAsync(x => x.IdempotencyKey == idempotencyKey, cancellationToken);

    public void Insert(WalletLedger ledger) => context.WalletLedgers.Add(ledger);
}

internal sealed class WalletTopUpRepository(FinanceDbContext context) : IWalletTopUpRepository
{
    public async Task<WalletTopUpRequest?> GetAsync(Guid id, CancellationToken cancellationToken = default) =>
        await context.WalletTopUpRequests.FirstOrDefaultAsync(x => x.Id == id, cancellationToken);

    public async Task<WalletTopUpRequest?> GetByIdempotencyKeyAsync(
        string idempotencyKey,
        CancellationToken cancellationToken = default) =>
        await context.WalletTopUpRequests.FirstOrDefaultAsync(x => x.IdempotencyKey == idempotencyKey, cancellationToken);

    public async Task<WalletTopUpRequest?> GetByReceiptKeyAsync(
        string receiptObjectKey,
        CancellationToken cancellationToken = default) =>
        await context.WalletTopUpRequests.FirstOrDefaultAsync(
            x => x.ReceiptObjectKey == receiptObjectKey,
            cancellationToken);

    public void Insert(WalletTopUpRequest request) => context.WalletTopUpRequests.Add(request);

    public void SetOriginalRowVersion(WalletTopUpRequest request, byte[] rowVersion) =>
        context.Entry(request).Property(x => x.RowVersion).OriginalValue = rowVersion;
}

internal sealed class WalletTransactionRepository(FinanceDbContext context) : IWalletTransactionRepository
{
    public void Insert(WalletTransaction transaction) => context.WalletTransactions.Add(transaction);
}

internal sealed class PaymentEntryRepository(FinanceDbContext context) : IPaymentEntryRepository
{
    public async Task<PaymentEntry?> GetAsync(Guid id, CancellationToken cancellationToken = default) =>
        await context.PaymentEntries.FirstOrDefaultAsync(x => x.Id == id, cancellationToken);

    public async Task<PaymentEntry?> GetByIdempotencyKeyAsync(
        string idempotencyKey,
        CancellationToken cancellationToken = default) =>
        await context.PaymentEntries.FirstOrDefaultAsync(x => x.IdempotencyKey == idempotencyKey, cancellationToken);

    public async Task<IReadOnlyList<PaymentEntry>> GetByInvoiceIdAsync(
        Guid invoiceId,
        CancellationToken cancellationToken = default) =>
        await context.PaymentEntries.Where(x => x.InvoiceId == invoiceId).ToListAsync(cancellationToken);

    public async Task<long> GetReversedTotalAsync(Guid paymentId, CancellationToken cancellationToken = default)
    {
        long? total = await context.PaymentEntries
            .Where(x => x.ParentPaymentId == paymentId && x.Type == PaymentEntryType.Reversal)
            .SumAsync(x => (long?)x.AmountMinorUnits, cancellationToken);
        return total ?? 0;
    }

    public void Insert(PaymentEntry entry) => context.PaymentEntries.Add(entry);
}

internal sealed class CreditNoteRepository(FinanceDbContext context) : ICreditNoteRepository
{
    public async Task<CreditNote?> GetAsync(Guid id, CancellationToken cancellationToken = default) =>
        await context.CreditNotes.FirstOrDefaultAsync(x => x.Id == id, cancellationToken);

    public async Task<IReadOnlyList<CreditNoteLine>> GetIssuedLinesForInvoiceAsync(
        Guid invoiceId,
        CancellationToken cancellationToken = default)
    {
        IQueryable<Guid> liveNoteIds = context.CreditNotes
            .Where(x => x.OriginalInvoiceId == invoiceId && x.Status == CreditNoteStatus.Issued)
            .Select(x => x.Id);

        return await context.CreditNoteLines
            .AsNoTracking()
            .Where(x => liveNoteIds.Contains(x.CreditNoteId))
            .ToListAsync(cancellationToken);
    }

    public void Insert(CreditNote note) => context.CreditNotes.Add(note);

    public void InsertLine(CreditNoteLine line) => context.CreditNoteLines.Add(line);

    public void SetOriginalRowVersion(CreditNote note, byte[] rowVersion) =>
        context.Entry(note).Property(x => x.RowVersion).OriginalValue = rowVersion;
}

internal sealed class FinanceMutationReceiptRepository(FinanceDbContext context) : IFinanceMutationReceiptRepository
{
    public async Task<FinanceMutationReceipt?> GetAsync(
        string operation,
        string idempotencyKey,
        CancellationToken cancellationToken = default) =>
        await context.FinanceMutationReceipts.FirstOrDefaultAsync(
            x => x.Operation == operation && x.IdempotencyKey == idempotencyKey,
            cancellationToken);

    public void Insert(FinanceMutationReceipt receipt) => context.FinanceMutationReceipts.Add(receipt);
}

internal sealed class ReconciliationRunRepository(FinanceDbContext context) : IReconciliationRunRepository
{
    public async Task<ReconciliationRun?> GetAsync(Guid id, CancellationToken cancellationToken = default) =>
        await context.ReconciliationRuns
            .Include(x => x.Issues)
            .FirstOrDefaultAsync(x => x.Id == id, cancellationToken);

    public async Task<ReconciliationRun?> GetByIssueIdAsync(Guid issueId, CancellationToken cancellationToken = default)
    {
        Guid runId = await context.ReconciliationIssues
            .AsNoTracking()
            .Where(x => x.Id == issueId)
            .Select(x => x.RunId)
            .FirstOrDefaultAsync(cancellationToken);

        return runId == Guid.Empty
            ? null
            : await GetAsync(runId, cancellationToken);
    }

    public void Insert(ReconciliationRun run) => context.ReconciliationRuns.Add(run);

    public void SetOriginalRowVersion(ReconciliationIssue issue, byte[] rowVersion) =>
        context.Entry(issue).Property(x => x.RowVersion).OriginalValue = rowVersion;
}
