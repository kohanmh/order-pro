namespace OrderPro.Modules.Finance.Application.Reconciliation.Queries.ReconcileFinance;

internal sealed class ReconcileFinanceQueryHandler(
    IReconciliationScanRepository repository,
    IDateTimeProvider clock)
    : IQueryHandler<ReconcileFinanceQuery, FinanceReconciliationResponse>
{
    public async Task<Result<FinanceReconciliationResponse>> Handle(
        ReconcileFinanceQuery request,
        CancellationToken cancellationToken)
    {
        FinanceReconciliationScanner.Snapshot snapshot =
            await FinanceReconciliationScanner.ScanAsync(repository, cancellationToken);

        return new FinanceReconciliationResponse(
            clock.UtcNow,
            snapshot.AccountsChecked,
            snapshot.WalletsChecked,
            snapshot.InvoicesChecked,
            snapshot.Issues
                .Select(x => new ReconciliationIssueResponse(
                    x.Scope,
                    x.ResourceId,
                    x.CachedMinorUnits,
                    x.LedgerMinorUnits,
                    x.DifferenceMinorUnits))
                .ToList());
    }
}
