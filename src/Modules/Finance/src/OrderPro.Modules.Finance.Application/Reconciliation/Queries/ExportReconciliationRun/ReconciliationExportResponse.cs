namespace OrderPro.Modules.Finance.Application.Reconciliation.Queries.ExportReconciliationRun;

public sealed record ReconciliationExportResponse(string FileName, string ContentType, byte[] Content);
