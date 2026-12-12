namespace OrderPro.Modules.Finance.Application.Reconciliation.Queries.ExportReconciliationRun;

public sealed record ExportReconciliationRunQuery(
    Guid RunId) : IQuery<ReconciliationExportResponse>;
