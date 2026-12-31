using OrderPro.Modules.Finance.Domain.ReconciliationRuns;
using System.Globalization;
using System.Text;

namespace OrderPro.Modules.Finance.Application.Reconciliation.Queries.ExportReconciliationRun;

internal sealed class ExportReconciliationRunQueryHandler(IExportReconciliationRunReadRepository repository)
    : IQueryHandler<ExportReconciliationRunQuery, ReconciliationExportResponse>
{
    public async Task<Result<ReconciliationExportResponse>> Handle(
        ExportReconciliationRunQuery request,
        CancellationToken cancellationToken)
    {

        bool exists = await repository.CountAsync(new { request.RunId }, cancellationToken) == 1;

        if (!exists)
        {
            return Result.Failure<ReconciliationExportResponse>(ReconciliationErrors.NotFound);
        }

        var issues = (await repository.ListAsync(new { request.RunId }, cancellationToken)).ToList();

        var csv = new StringBuilder();
        csv.AppendLine(
            "IssueId,Scope,ResourceId,CachedMinorUnits,LedgerMinorUnits,DifferenceMinorUnits,Status,AssignedTo,AcknowledgedBy,AcknowledgedAtUtc,ResolvedBy,ResolvedAtUtc,ResolutionNote");

        foreach (IssueRow issue in issues)
        {
            csv.Append(CultureInfo.InvariantCulture, $"{issue.Id},");
            csv.Append(CultureInfo.InvariantCulture, $"{Csv(issue.Scope)},");
            csv.Append(CultureInfo.InvariantCulture, $"{issue.ResourceId},");
            csv.Append(CultureInfo.InvariantCulture, $"{issue.CachedMinorUnits},");
            csv.Append(CultureInfo.InvariantCulture, $"{issue.LedgerMinorUnits},");
            csv.Append(CultureInfo.InvariantCulture, $"{issue.DifferenceMinorUnits},");
            csv.Append(CultureInfo.InvariantCulture, $"{Csv(issue.Status)},");
            csv.Append(CultureInfo.InvariantCulture, $"{issue.AssignedTo},");
            csv.Append(CultureInfo.InvariantCulture, $"{issue.AcknowledgedBy},");
            csv.Append(CultureInfo.InvariantCulture, $"{Iso(issue.AcknowledgedAtUtc)},");
            csv.Append(CultureInfo.InvariantCulture, $"{issue.ResolvedBy},");
            csv.Append(CultureInfo.InvariantCulture, $"{Iso(issue.ResolvedAtUtc)},");
            csv.AppendLine(Csv(issue.ResolutionNote));
        }

        byte[] bytes = Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes(csv.ToString())).ToArray();
        return new ReconciliationExportResponse(
            $"reconciliation-{request.RunId:N}.csv",
            "text/csv; charset=utf-8",
            bytes);
    }

    private static string Iso(DateTime? value) =>
        value?.ToString("O", CultureInfo.InvariantCulture) ?? string.Empty;

    private static string Csv(string? value)
    {
        string raw = value ?? string.Empty;
        if (raw.Contains('"') || raw.Contains(',') || raw.Contains('\n') || raw.Contains('\r'))
        {
            return $"\"{raw.Replace("\"", "\"\"", StringComparison.Ordinal)}\"";
        }

        return raw;
    }

    internal sealed record IssueRow(
        Guid Id,
        string Scope,
        Guid ResourceId,
        long CachedMinorUnits,
        long LedgerMinorUnits,
        long DifferenceMinorUnits,
        string Status,
        Guid? AssignedTo,
        Guid? AcknowledgedBy,
        DateTime? AcknowledgedAtUtc,
        Guid? ResolvedBy,
        DateTime? ResolvedAtUtc,
        string ResolutionNote);
}

internal interface IExportReconciliationRunReadRepository : OrderPro.BuildingBlocks.Application.Data.IQueryRepository
{
    Task<int> CountAsync(object parameters, CancellationToken cancellationToken);
    Task<IReadOnlyList<ExportReconciliationRunQueryHandler.IssueRow>> ListAsync(object parameters, CancellationToken cancellationToken);
}
