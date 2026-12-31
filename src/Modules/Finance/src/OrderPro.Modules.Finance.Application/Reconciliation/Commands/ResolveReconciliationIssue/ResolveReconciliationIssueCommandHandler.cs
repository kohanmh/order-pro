using OrderPro.Modules.Finance.Domain.ReconciliationRuns;
using OrderPro.Modules.Finance.Domain.ReconciliationRuns.ReconciliationIssues;
using OrderPro.Modules.Finance.Application.Abstractions.Concurrency;
using OrderPro.Modules.Finance.Application.Abstractions.Data;
using OrderPro.Modules.Finance.Application.Reconciliation.Queries.GetReconciliationRun;

namespace OrderPro.Modules.Finance.Application.Reconciliation.Commands.ResolveReconciliationIssue;

internal sealed class ResolveReconciliationIssueCommandHandler(
    IReconciliationRunCommandRepository runs,
    IDateTimeProvider clock,
    IUnitOfWork unitOfWork)
    : ICommandHandler<ResolveReconciliationIssueCommand, ReconciliationIssueDetailResponse>
{
    public async Task<Result<ReconciliationIssueDetailResponse>> Handle(
        ResolveReconciliationIssueCommand request,
        CancellationToken cancellationToken)
    {
        ReconciliationRun? run = await runs.GetByIssueIdAsync(request.IssueId, cancellationToken);
        if (run is null)
        {
            return Result.Failure<ReconciliationIssueDetailResponse>(ReconciliationErrors.IssueNotFound);
        }

        ReconciliationIssue issue = run.Issues.Single(x => x.Id == request.IssueId);
        Result<byte[]> rowVersion = RowVersionParser.Parse(request.RowVersion);
        if (rowVersion.IsFailure)
        {
            return Result.Failure<ReconciliationIssueDetailResponse>(rowVersion.Error);
        }

        runs.SetOriginalRowVersion(issue, rowVersion.Value);
        Result resolved = run.ResolveIssue(request.IssueId, request.ActorId, request.Note, clock.UtcNow);
        if (resolved.IsFailure)
        {
            return Result.Failure<ReconciliationIssueDetailResponse>(resolved.Error);
        }

        Result save = await unitOfWork.SaveAsync(
            ReconciliationErrors.ConcurrencyConflict,
            ReconciliationErrors.WriteConflict,
            cancellationToken);
        return save.IsFailure
            ? Result.Failure<ReconciliationIssueDetailResponse>(save.Error)
            : ReconciliationRunMappings.Issue(issue);
    }
}
