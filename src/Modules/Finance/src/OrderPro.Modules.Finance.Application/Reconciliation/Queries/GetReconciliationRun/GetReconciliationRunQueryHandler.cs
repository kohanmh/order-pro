using OrderPro.Modules.Finance.Domain.ReconciliationRuns;

namespace OrderPro.Modules.Finance.Application.Reconciliation.Queries.GetReconciliationRun;

internal sealed class GetReconciliationRunQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<GetReconciliationRunQuery, ReconciliationRunDetailResponse>
{
    public async Task<Result<ReconciliationRunDetailResponse>> Handle(
        GetReconciliationRunQuery request,
        CancellationToken cancellationToken)
    {
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
        string reconciliationSql = $"""
                SELECT 
                    [Id] AS {nameof(RunRow.Id)}, 
                    [StartedBy] AS {nameof(RunRow.StartedBy)}, 
                    [StartedAtUtc] AS {nameof(RunRow.StartedAtUtc)}, 
                    [CompletedAtUtc] AS {nameof(RunRow.CompletedAtUtc)},
                    [AccountsChecked] AS {nameof(RunRow.AccountsChecked)}, 
                    [WalletsChecked] AS {nameof(RunRow.WalletsChecked)}, 
                    [InvoicesChecked] AS {nameof(RunRow.InvoicesChecked)}, 
                    [IssueCount] AS {nameof(RunRow.IssueCount)}
                FROM [finance].ReconciliationRuns
                WHERE [Id] = @RunId
                """;
        RunRow? run = await connection.QuerySingleOrDefaultAsync<RunRow>(
            new CommandDefinition(reconciliationSql, new { request.RunId }, cancellationToken: cancellationToken));

        if (run is null)
        {
            return Result.Failure<ReconciliationRunDetailResponse>(ReconciliationErrors.NotFound);
        }

        string issuesSql =
            $"""
            SELECT 
                [Id] AS {nameof(IssueRow.Id)}, 
                [RunId] AS {nameof(IssueRow.RunId)}, 
                [Scope] AS {nameof(IssueRow.Scope)}, 
                [ResourceId] AS {nameof(IssueRow.ResourceId)}, 
                [CachedMinorUnits] AS {nameof(IssueRow.CachedMinorUnits)}, 
                [LedgerMinorUnits] AS {nameof(IssueRow.LedgerMinorUnits)}, 
                [DifferenceMinorUnits] AS {nameof(IssueRow.DifferenceMinorUnits)},
                [Status] AS {nameof(IssueRow.Status)}, 
                [AssignedTo] AS {nameof(IssueRow.AssignedTo)}, 
                [AcknowledgedBy] AS {nameof(IssueRow.AcknowledgedBy)}, 
                [AcknowledgedAtUtc] AS {nameof(IssueRow.AcknowledgedAtUtc)}, 
                [ResolvedBy] AS {nameof(IssueRow.ResolvedBy)}, 
                [ResolvedAtUtc] AS {nameof(IssueRow.ResolvedAtUtc)},
                [ResolutionNote] AS {nameof(IssueRow.ResolutionNote)}, 
                [RowVersion] AS {nameof(IssueRow.RowVersion)}
            FROM [finance].[ReconciliationIssues]
            WHERE [RunId] = @RunId
            ORDER BY [Scope], [ResourceId];
            """;
        List<IssueRow> issues = (await connection.QueryAsync<IssueRow>(
            new CommandDefinition(issuesSql, new { request.RunId }, cancellationToken: cancellationToken))).AsList();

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
