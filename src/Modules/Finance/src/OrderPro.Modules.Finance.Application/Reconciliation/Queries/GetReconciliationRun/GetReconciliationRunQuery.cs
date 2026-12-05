using OrderPro.Modules.Finance.Domain.ReconciliationRuns;
using OrderPro.Modules.Finance.Domain.ReconciliationRuns.ReconciliationIssues;
using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Finance.Application.Reconciliation.Queries.GetReconciliationRun;

public sealed record GetReconciliationRunQuery(Guid RunId) : IQuery<ReconciliationRunDetailResponse>;

public sealed record ReconciliationIssueDetailResponse(
    Guid Id,
    Guid RunId,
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
    string ResolutionNote,
    string RowVersion);

public sealed record ReconciliationRunDetailResponse(
    Guid Id,
    Guid StartedBy,
    DateTime StartedAtUtc,
    DateTime CompletedAtUtc,
    int AccountsChecked,
    int WalletsChecked,
    int InvoicesChecked,
    int IssueCount,
    IReadOnlyList<ReconciliationIssueDetailResponse> Issues);

internal static class ReconciliationRunMappings
{
    internal static ReconciliationIssueDetailResponse Issue(ReconciliationIssue issue) =>
        new(
            issue.Id,
            issue.RunId,
            issue.Scope,
            issue.ResourceId,
            issue.CachedMinorUnits,
            issue.LedgerMinorUnits,
            issue.DifferenceMinorUnits,
            issue.Status.ToString(),
            issue.AssignedTo,
            issue.AcknowledgedBy,
            issue.AcknowledgedAtUtc,
            issue.ResolvedBy,
            issue.ResolvedAtUtc,
            issue.ResolutionNote,
            Convert.ToBase64String(issue.RowVersion));
}

internal sealed class GetReconciliationRunQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<GetReconciliationRunQuery, ReconciliationRunDetailResponse>
{
    public async Task<Result<ReconciliationRunDetailResponse>> Handle(
        GetReconciliationRunQuery request,
        CancellationToken cancellationToken)
    {
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);

        RunRow? run = await connection.QuerySingleOrDefaultAsync<RunRow>(
            new CommandDefinition(
                """
                SELECT Id, StartedBy, StartedAtUtc, CompletedAtUtc,
                       AccountsChecked, WalletsChecked, InvoicesChecked, IssueCount
                FROM [finance].ReconciliationRuns
                WHERE Id = @RunId
                """,
                new { request.RunId },
                cancellationToken: cancellationToken));

        if (run is null)
        {
            return Result.Failure<ReconciliationRunDetailResponse>(ReconciliationErrors.NotFound);
        }

        List<IssueRow> issues = (await connection.QueryAsync<IssueRow>(
            new CommandDefinition(
                """
                SELECT Id, RunId, Scope, ResourceId, CachedMinorUnits, LedgerMinorUnits, DifferenceMinorUnits,
                       Status, AssignedTo, AcknowledgedBy, AcknowledgedAtUtc, ResolvedBy, ResolvedAtUtc,
                       ResolutionNote, RowVersion
                FROM [finance].ReconciliationIssues
                WHERE RunId = @RunId
                ORDER BY Scope, ResourceId
                """,
                new { request.RunId },
                cancellationToken: cancellationToken))).AsList();

        return new ReconciliationRunDetailResponse(
            run.Id,
            run.StartedBy,
            run.StartedAtUtc,
            run.CompletedAtUtc,
            run.AccountsChecked,
            run.WalletsChecked,
            run.InvoicesChecked,
            run.IssueCount,
            issues.Select(x => new ReconciliationIssueDetailResponse(
                x.Id,
                x.RunId,
                x.Scope,
                x.ResourceId,
                x.CachedMinorUnits,
                x.LedgerMinorUnits,
                x.DifferenceMinorUnits,
                x.Status,
                x.AssignedTo,
                x.AcknowledgedBy,
                x.AcknowledgedAtUtc,
                x.ResolvedBy,
                x.ResolvedAtUtc,
                x.ResolutionNote,
                Convert.ToBase64String(x.RowVersion))).ToList());
    }

    private sealed record RunRow(
        Guid Id,
        Guid StartedBy,
        DateTime StartedAtUtc,
        DateTime CompletedAtUtc,
        int AccountsChecked,
        int WalletsChecked,
        int InvoicesChecked,
        int IssueCount);

    private sealed record IssueRow(
        Guid Id,
        Guid RunId,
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
        string ResolutionNote,
        byte[] RowVersion);
}
