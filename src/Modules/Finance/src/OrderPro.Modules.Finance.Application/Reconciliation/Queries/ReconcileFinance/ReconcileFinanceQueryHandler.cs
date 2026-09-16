using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Finance.Domain.Credits;
using OrderPro.Modules.Finance.Domain.Invoices;
using OrderPro.Modules.Finance.Domain.Wallets;

namespace OrderPro.Modules.Finance.Application.Reconciliation.Queries.ReconcileFinance;

internal sealed class ReconcileFinanceQueryHandler(
    IDbConnectionFactory dbConnectionFactory,
    IDateTimeProvider clock)
    : IQueryHandler<ReconcileFinanceQuery, FinanceReconciliationResponse>
{
    public async Task<Result<FinanceReconciliationResponse>> Handle(
        ReconcileFinanceQuery request,
        CancellationToken cancellationToken)
    {
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync();
        List<ReconciliationIssueResponse> issues = [];

        List<CreditAccountRow> accounts = (await connection.QueryAsync<CreditAccountRow>(
            """
            SELECT Id, CustomerId, CommittedMinorUnits, ReservedMinorUnits
            FROM [finance].CreditAccounts
            """)).AsList();

        foreach (CreditAccountRow account in accounts)
        {
            List<CreditLedgerRow> ledger = (await connection.QueryAsync<CreditLedgerRow>(
                """
                SELECT Operation, AmountMinorUnits, BalanceAfterMinorUnits, OccurredAtUtc, Id
                FROM [finance].CreditLedger
                WHERE CustomerId = @CustomerId
                """,
                new { account.CustomerId })).AsList();

            long reserved = ledger.Where(x => x.Operation == nameof(CreditOperationType.Reserved)).Sum(x => x.AmountMinorUnits)
                - ledger.Where(x => x.Operation is nameof(CreditOperationType.Committed) or nameof(CreditOperationType.Released))
                    .Sum(x => x.AmountMinorUnits);
            if (reserved != account.ReservedMinorUnits)
            {
                issues.Add(new(
                    "credit_reserved",
                    account.Id,
                    account.ReservedMinorUnits,
                    reserved,
                    account.ReservedMinorUnits - reserved));
            }

            long committed = 0;
            foreach (CreditLedgerRow entry in ledger.OrderBy(x => x.OccurredAtUtc).ThenBy(x => x.Id))
            {
                if (entry.Operation == nameof(CreditOperationType.Committed))
                {
                    committed = checked(committed + entry.AmountMinorUnits);
                }
                else if (entry.Operation == nameof(CreditOperationType.Adjusted) && entry.BalanceAfterMinorUnits.HasValue)
                {
                    committed = entry.BalanceAfterMinorUnits.Value;
                }
            }

            if (committed != account.CommittedMinorUnits)
            {
                issues.Add(new(
                    "credit_committed",
                    account.Id,
                    account.CommittedMinorUnits,
                    committed,
                    account.CommittedMinorUnits - committed));
            }
        }

        List<WalletRow> wallets = (await connection.QueryAsync<WalletRow>(
            "SELECT Id, CustomerId, BalanceMinorUnits FROM [finance].Wallets")).AsList();
        foreach (WalletRow wallet in wallets)
        {
            List<WalletLedgerRow> entries = (await connection.QueryAsync<WalletLedgerRow>(
                """
                SELECT Operation, AmountMinorUnits
                FROM [finance].WalletLedger
                WHERE CustomerId = @CustomerId
                """,
                new { wallet.CustomerId })).AsList();
            long balance = entries
                .Where(x => x.Operation is nameof(WalletOperationType.WalletOpened)
                    or nameof(WalletOperationType.Deposited)
                    or nameof(WalletOperationType.Refunded))
                .Sum(x => x.AmountMinorUnits)
                - entries
                    .Where(x => x.Operation is nameof(WalletOperationType.Debited) or nameof(WalletOperationType.Withdrawn))
                    .Sum(x => x.AmountMinorUnits);
            if (balance != wallet.BalanceMinorUnits)
            {
                issues.Add(new("wallet", wallet.Id, wallet.BalanceMinorUnits, balance, wallet.BalanceMinorUnits - balance));
            }
        }

        List<InvoiceRow> invoices = (await connection.QueryAsync<InvoiceRow>(
            "SELECT Id, PaidMinorUnits FROM [finance].Invoices")).AsList();
        foreach (InvoiceRow invoice in invoices)
        {
            List<PaymentRow> entries = (await connection.QueryAsync<PaymentRow>(
                """
                SELECT Type, AmountMinorUnits
                FROM [finance].PaymentLedger
                WHERE InvoiceId = @InvoiceId
                """,
                new { InvoiceId = invoice.Id })).AsList();
            long paid = entries.Where(x => x.Type == nameof(PaymentEntryType.Payment)).Sum(x => x.AmountMinorUnits)
                - entries.Where(x => x.Type == nameof(PaymentEntryType.Reversal)).Sum(x => x.AmountMinorUnits);
            if (paid != invoice.PaidMinorUnits)
            {
                issues.Add(new(
                    "invoice_paid",
                    invoice.Id,
                    invoice.PaidMinorUnits,
                    paid,
                    invoice.PaidMinorUnits - paid));
            }
        }

        return new FinanceReconciliationResponse(
            clock.UtcNow,
            accounts.Count,
            wallets.Count,
            invoices.Count,
            issues);
    }

    private sealed record CreditAccountRow(Guid Id, Guid CustomerId, long CommittedMinorUnits, long ReservedMinorUnits);

    private sealed record CreditLedgerRow(
        string Operation,
        long AmountMinorUnits,
        long? BalanceAfterMinorUnits,
        DateTime OccurredAtUtc,
        Guid Id);

    private sealed record WalletRow(Guid Id, Guid CustomerId, long BalanceMinorUnits);

    private sealed record WalletLedgerRow(string Operation, long AmountMinorUnits);

    private sealed record InvoiceRow(Guid Id, long PaidMinorUnits);

    private sealed record PaymentRow(string Type, long AmountMinorUnits);
}
