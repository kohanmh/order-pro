using OrderPro.Modules.Finance.Domain.ReconciliationRuns;
using System.Data.Common;
using System.Globalization;
using System.Text;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Finance.Application.Reconciliation.Queries.ExportReconciliationRun;

public sealed record ExportReconciliationRunQuery(Guid RunId) : IQuery<ReconciliationExportResponse>;

public sealed record ReconciliationExportResponse(string FileName, string ContentType, byte[] Content);

internal sealed class ExportReconciliationRunQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<ExportReconciliationRunQuery, ReconciliationExportResponse>
{
    public async Task<Result<ReconciliationExportResponse>> Handle(
        ExportReconciliationRunQuery request,
        CancellationToken cancellationToken)
    {
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);

        bool exists = await connection.ExecuteScalarAsync<int>(
            new CommandDefinition(
                "SELECT CASE WHEN EXISTS (SELECT 1 FROM [finance].ReconciliationRuns WHERE Id = @RunId) THEN 1 ELSE 0 END",
                new { request.RunId },
                cancellationToken: cancellationToken)) == 1;

        if (!exists)
        {
            return Result.Failure<ReconciliationExportResponse>(ReconciliationErrors.NotFound);
        }

        List<IssueRow> issues = (await connection.QueryAsync<IssueRow>(
            new CommandDefinition(
                """
                SELECT Id, Scope, ResourceId, CachedMinorUnits, LedgerMinorUnits, DifferenceMinorUnits,
                       Status, AssignedTo, AcknowledgedBy, AcknowledgedAtUtc, ResolvedBy, ResolvedAtUtc, ResolutionNote
                FROM [finance].ReconciliationIssues
                WHERE RunId = @RunId
                ORDER BY Scope, ResourceId
                """,
                new { request.RunId },
                cancellationToken: cancellationToken))).AsList();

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

    private sealed record IssueRow(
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
