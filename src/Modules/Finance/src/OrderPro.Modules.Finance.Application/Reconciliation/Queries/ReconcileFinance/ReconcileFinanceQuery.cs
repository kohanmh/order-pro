using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Finance.Application.Reconciliation.Queries.ReconcileFinance;

public sealed record ReconcileFinanceQuery() : IQuery<FinanceReconciliationResponse>;

public sealed record ReconciliationIssueResponse(
    string Scope,
    Guid ResourceId,
    long CachedMinorUnits,
    long LedgerMinorUnits,
    long DifferenceMinorUnits);

public sealed record FinanceReconciliationResponse(
    DateTime AsOfUtc,
    int AccountsChecked,
    int WalletsChecked,
    int InvoicesChecked,
    IReadOnlyList<ReconciliationIssueResponse> Issues);
