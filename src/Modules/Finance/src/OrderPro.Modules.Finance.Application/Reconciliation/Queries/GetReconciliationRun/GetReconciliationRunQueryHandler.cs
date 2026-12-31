using OrderPro.Modules.Finance.Domain.ReconciliationRuns;

namespace OrderPro.Modules.Finance.Application.Reconciliation.Queries.GetReconciliationRun;

internal sealed class GetReconciliationRunQueryHandler(IGetReconciliationRunReadRepository repository)
    : IQueryHandler<GetReconciliationRunQuery, ReconciliationRunDetailResponse>
{
    public async Task<Result<ReconciliationRunDetailResponse>> Handle(
        GetReconciliationRunQuery request,
        CancellationToken cancellationToken)
    {
        RunRow? run = await repository.FindAsync(new { request.RunId }, cancellationToken);

        if (run is null)
        {
            return Result.Failure<ReconciliationRunDetailResponse>(ReconciliationErrors.NotFound);
        }

        var issues = (await repository.ListAsync(new { request.RunId }, cancellationToken)).ToList();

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

    internal sealed record RunRow(
        Guid Id,
        Guid StartedBy,
        DateTime StartedAtUtc,
        DateTime CompletedAtUtc,
        int AccountsChecked,
        int WalletsChecked,
        int InvoicesChecked,
        int IssueCount);

    internal sealed record IssueRow(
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

internal interface IGetReconciliationRunReadRepository : OrderPro.BuildingBlocks.Application.Data.IQueryRepository
{
    Task<GetReconciliationRunQueryHandler.RunRow?> FindAsync(object parameters, CancellationToken cancellationToken);
    Task<IReadOnlyList<GetReconciliationRunQueryHandler.IssueRow>> ListAsync(object parameters, CancellationToken cancellationToken);
}
