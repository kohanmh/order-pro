using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Infrastructure.Data.Queries;
using OrderPro.Modules.Finance.Application.Reconciliation;
using static OrderPro.Modules.Finance.Application.Reconciliation.FinanceReconciliationScanner;

namespace OrderPro.Modules.Finance.Infrastructure.Reconciliation;

internal sealed class ReconciliationScanRepository(IDapperQueryExecutor<FinanceQueryModule> executor) : IReconciliationScanRepository
{
    public Task<IReadOnlyList<CreditAccountRow>> AccountsAsync(CancellationToken cancellationToken)
    {
        const string sql = $"""
            SELECT
                [Id] AS {nameof(CreditAccountRow.Id)},
                [CustomerId] AS {nameof(CreditAccountRow.CustomerId)},
                [CommittedMinorUnits] AS {nameof(CreditAccountRow.CommittedMinorUnits)},
                [ReservedMinorUnits] AS {nameof(CreditAccountRow.ReservedMinorUnits)}
            FROM [finance].CreditAccounts
            """;
        return executor.QueryAsync<CreditAccountRow>(QueryConsistency.Strong, "finance.ReconcileAccounts", sql, null, cancellationToken);
    }

    public Task<IReadOnlyList<CreditLedgerRow>> CreditLedgerAsync(Guid[] customerIds, CancellationToken cancellationToken)
    {
        const string sql = $"""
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
        return executor.QueryAsync<CreditLedgerRow>(QueryConsistency.Strong, "finance.ReconcileCreditLedger", sql, new { CustomerIds = customerIds }, cancellationToken);
    }

    public Task<IReadOnlyList<WalletRow>> WalletsAsync(CancellationToken cancellationToken)
    {
        const string sql = $"""
                SELECT
                    Id AS {nameof(WalletRow.Id)},
                    CustomerId AS {nameof(WalletRow.CustomerId)},
                    BalanceMinorUnits AS {nameof(WalletRow.BalanceMinorUnits)}
                FROM [finance].Wallets
            """;
        return executor.QueryAsync<WalletRow>(QueryConsistency.Strong, "finance.ReconcileWallets", sql, null, cancellationToken);
    }

    public Task<IReadOnlyList<WalletLedgerRow>> WalletLedgerAsync(Guid[] customerIds, CancellationToken cancellationToken)
    {
        const string sql = $"""
                SELECT
                    [CustomerId] AS {nameof(WalletLedgerRow.CustomerId)},
                    [Operation] AS {nameof(WalletLedgerRow.Operation)},
                    [AmountMinorUnits] AS {nameof(WalletLedgerRow.AmountMinorUnits)}
                FROM [finance].[WalletLedger]
                WHERE [CustomerId] IN @CustomerIds;
            """;
        return executor.QueryAsync<WalletLedgerRow>(QueryConsistency.Strong, "finance.ReconcileWalletLedger", sql, new { CustomerIds = customerIds }, cancellationToken);
    }

    public Task<IReadOnlyList<InvoiceRow>> InvoicesAsync(CancellationToken cancellationToken)
    {
        const string sql = $"""
            SELECT
                Id AS {nameof(InvoiceRow.Id)},
                PaidMinorUnits AS {nameof(InvoiceRow.PaidMinorUnits)}
            FROM [finance].Invoices
        """;
        return executor.QueryAsync<InvoiceRow>(QueryConsistency.Strong, "finance.ReconcileInvoices", sql, null, cancellationToken);
    }

    public Task<IReadOnlyList<PaymentRow>> PaymentsAsync(Guid[] invoiceIds, CancellationToken cancellationToken)
    {
        const string sql = $"""
            SELECT
                [InvoiceId] AS {nameof(PaymentRow.InvoiceId)},
                [Type] AS {nameof(PaymentRow.Type)},
                [AmountMinorUnits] AS {nameof(PaymentRow.AmountMinorUnits)}
            FROM [finance].[PaymentLedger]
            WHERE [InvoiceId] IN @InvoiceIds
            """;
        return executor.QueryAsync<PaymentRow>(QueryConsistency.Strong, "finance.ReconcilePayments", sql, new { InvoiceIds = invoiceIds }, cancellationToken);
    }
}
