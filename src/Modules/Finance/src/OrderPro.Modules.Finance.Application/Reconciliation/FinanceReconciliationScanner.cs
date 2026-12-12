using OrderPro.Modules.Finance.Domain.CreditAccounts;
using OrderPro.Modules.Finance.Domain.Invoices.PaymentEntries;
using OrderPro.Modules.Finance.Domain.WalletTransactions;

namespace OrderPro.Modules.Finance.Application.Reconciliation;

internal static class FinanceReconciliationScanner
{
    internal const int BatchSize = 500;

    internal sealed record Snapshot(
        int AccountsChecked,
        int WalletsChecked,
        int InvoicesChecked,
        IReadOnlyList<Issue> Issues);

    internal sealed record Issue(
        string Scope,
        Guid ResourceId,
        long CachedMinorUnits,
        long LedgerMinorUnits,
        long DifferenceMinorUnits);

    internal static async Task<Snapshot> ScanAsync(DbConnection connection, CancellationToken cancellationToken)
    {
        List<Issue> issues = [];
        string accountSql =
            $"""
            SELECT 
                [Id] AS {nameof(CreditAccountRow.Id)}, 
                [CustomerId] AS {nameof(CreditAccountRow.CustomerId)}, 
                [CommittedMinorUnits] AS {nameof(CreditAccountRow.CommittedMinorUnits)}, 
                [ReservedMinorUnits] AS {nameof(CreditAccountRow.ReservedMinorUnits)}
            FROM [finance].CreditAccounts
            """;
        List<CreditAccountRow> accounts = (await connection.QueryAsync<CreditAccountRow>(
            new CommandDefinition(accountSql, cancellationToken: cancellationToken))).AsList();

        foreach (CreditAccountRow[] batch in Chunk(accounts, BatchSize))
        {
            Guid[] customerIds = [.. batch.Select(x => x.CustomerId).Distinct()];
            string creditLedgerSql = $"""
                SELECT 
                    [CustomerId] AS {nameof(CreditLedgerRow.CustomerId)}, 
                    [Operation] AS {nameof(CreditLedgerRow.Operation)}, 
                    [AmountMinorUnits] AS {nameof(CreditLedgerRow.AmountMinorUnits)}, 
                    [BalanceAfterMinorUnits] AS {nameof(CreditLedgerRow.BalanceAfterMinorUnits)}, 
                    [OccurredAtUtc] AS {nameof(CreditLedgerRow.OccurredAtUtc)}, 
                    [Id] AS {nameof(CreditLedgerRow.Id)}
                FROM [finance].CreditLedger
                WHERE [CustomerId] IN @CustomerIds
            """;
            List<CreditLedgerRow> ledgerRows = customerIds.Length == 0
                ? []
                : (await connection.QueryAsync<CreditLedgerRow>(
                    new CommandDefinition(creditLedgerSql, new { CustomerIds = customerIds }, cancellationToken: cancellationToken))).AsList();

            ILookup<Guid, CreditLedgerRow> byCustomer = ledgerRows.ToLookup(x => x.CustomerId);
            foreach (CreditAccountRow account in batch)
            {
                List<CreditLedgerRow> ledger = [.. byCustomer[account.CustomerId]];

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
        }
        string walletsSql =
            $"""
                SELECT 
                    Id AS {nameof(WalletRow.Id)}, 
                    CustomerId AS {nameof(WalletRow.CustomerId)}, 
                    BalanceMinorUnits AS {nameof(WalletRow.BalanceMinorUnits)}
                FROM [finance].Wallets
            """;
        List<WalletRow> wallets = (await connection.QueryAsync<WalletRow>(
            new CommandDefinition(walletsSql, cancellationToken: cancellationToken))).AsList();

        string ledgerSql =
            $"""
                SELECT 
                    [CustomerId] AS {nameof(WalletLedgerRow.CustomerId)}, 
                    [Operation] AS {nameof(WalletLedgerRow.Operation)}, 
                    [AmountMinorUnits] AS {nameof(WalletLedgerRow.AmountMinorUnits)}
                FROM [finance].[WalletLedger]
                WHERE [CustomerId] IN @CustomerIds;
            """;
        foreach (WalletRow[] batch in Chunk(wallets, BatchSize))
        {
            Guid[] customerIds = batch.Select(x => x.CustomerId).Distinct().ToArray();

            List<WalletLedgerRow> ledgerRows = customerIds.Length == 0
                ? []
                : (await connection.QueryAsync<WalletLedgerRow>(
                    new CommandDefinition(ledgerSql, new { CustomerIds = customerIds }, cancellationToken: cancellationToken))).AsList();

            ILookup<Guid, WalletLedgerRow> byCustomer = ledgerRows.ToLookup(x => x.CustomerId);
            foreach (WalletRow wallet in batch)
            {
                List<WalletLedgerRow> entries = [.. byCustomer[wallet.CustomerId]];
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
        }
        string invoicesSql =
        $"""
            SELECT 
                Id AS {nameof(InvoiceRow.Id)}, 
                PaidMinorUnits AS {nameof(InvoiceRow.PaidMinorUnits)}
            FROM [finance].Invoices
        """;
        List<InvoiceRow> invoices = (await connection.QueryAsync<InvoiceRow>(
            new CommandDefinition(invoicesSql, cancellationToken: cancellationToken))).AsList();

        const string paymentSql =
            $"""
            SELECT 
                [InvoiceId] AS {nameof(PaymentRow.InvoiceId)}, 
                [Type] AS {nameof(PaymentRow.Type)}, 
                [AmountMinorUnits] AS {nameof(PaymentRow.AmountMinorUnits)}
            FROM [finance].[PaymentLedger]
            WHERE [InvoiceId] IN @InvoiceIds
            """;

        foreach (InvoiceRow[] batch in Chunk(invoices, BatchSize))
        {
            Guid[] invoiceIds = [.. batch.Select(x => x.Id)];
            List<PaymentRow> paymentRows = invoiceIds.Length == 0
                ? []
                : (await connection.QueryAsync<PaymentRow>(
                    new CommandDefinition(paymentSql, new { InvoiceIds = invoiceIds }, cancellationToken: cancellationToken))).AsList();

            ILookup<Guid, PaymentRow> byInvoice = paymentRows.ToLookup(x => x.InvoiceId);
            foreach (InvoiceRow invoice in batch)
            {
                List<PaymentRow> entries = [.. byInvoice[invoice.Id]];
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
        }

        return new Snapshot(accounts.Count, wallets.Count, invoices.Count, issues);
    }

    private static IEnumerable<T[]> Chunk<T>(IReadOnlyList<T> source, int size)
    {
        if (source.Count == 0)
        {
            yield break;
        }

        for (int offset = 0; offset < source.Count; offset += size)
        {
            int length = Math.Min(size, source.Count - offset);
            var chunk = new T[length];
            for (int i = 0; i < length; i++)
            {
                chunk[i] = source[offset + i];
            }

            yield return chunk;
        }
    }

    private sealed record CreditAccountRow(
        Guid Id,
        Guid CustomerId,
        long CommittedMinorUnits,
        long ReservedMinorUnits);

    private sealed record CreditLedgerRow(
        Guid CustomerId,
        string Operation,
        long AmountMinorUnits,
        long? BalanceAfterMinorUnits,
        DateTime OccurredAtUtc,
        Guid Id);

    private sealed record WalletRow(Guid Id, Guid CustomerId, long BalanceMinorUnits);

    private sealed record WalletLedgerRow(Guid CustomerId, string Operation, long AmountMinorUnits);

    private sealed record InvoiceRow(Guid Id, long PaidMinorUnits);

    private sealed record PaymentRow(Guid InvoiceId, string Type, long AmountMinorUnits);
}
