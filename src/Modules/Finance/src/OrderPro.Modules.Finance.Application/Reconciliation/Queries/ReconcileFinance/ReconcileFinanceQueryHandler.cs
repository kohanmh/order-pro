using System.Data.Common;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;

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
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
        FinanceReconciliationScanner.Snapshot snapshot =
            await FinanceReconciliationScanner.ScanAsync(connection, cancellationToken);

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
