namespace OrderPro.Modules.Finance.Application.Reconciliation;

internal interface IReconciliationScanRepository : OrderPro.BuildingBlocks.Application.Data.IQueryRepository
{
    Task<IReadOnlyList<FinanceReconciliationScanner.CreditAccountRow>> AccountsAsync(CancellationToken cancellationToken);
    Task<IReadOnlyList<FinanceReconciliationScanner.CreditLedgerRow>> CreditLedgerAsync(Guid[] customerIds, CancellationToken cancellationToken);
    Task<IReadOnlyList<FinanceReconciliationScanner.WalletRow>> WalletsAsync(CancellationToken cancellationToken);
    Task<IReadOnlyList<FinanceReconciliationScanner.WalletLedgerRow>> WalletLedgerAsync(Guid[] customerIds, CancellationToken cancellationToken);
    Task<IReadOnlyList<FinanceReconciliationScanner.InvoiceRow>> InvoicesAsync(CancellationToken cancellationToken);
    Task<IReadOnlyList<FinanceReconciliationScanner.PaymentRow>> PaymentsAsync(Guid[] invoiceIds, CancellationToken cancellationToken);
}
