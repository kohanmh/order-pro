using OrderPro.Modules.Finance.Domain.ReconciliationRuns;
using OrderPro.Modules.Finance.Application.Abstractions.Data;

namespace OrderPro.Modules.Finance.Application.Reconciliation.Commands.StartReconciliationRun;

internal sealed class StartReconciliationRunCommandHandler(
    IReconciliationScanRepository repository,
    IReconciliationRunCommandRepository runs,
    IDateTimeProvider clock,
    IUnitOfWork unitOfWork) : ICommandHandler<StartReconciliationRunCommand, ReconciliationRunResponse>
{
    public async Task<Result<ReconciliationRunResponse>> Handle(
        StartReconciliationRunCommand request,
        CancellationToken cancellationToken)
    {
        DateTime startedAt = clock.UtcNow;
        FinanceReconciliationScanner.Snapshot snapshot =
            await FinanceReconciliationScanner.ScanAsync(repository, cancellationToken);
        DateTime completedAt = clock.UtcNow;

        Result<ReconciliationRun> created = ReconciliationRun.Create(
            request.ActorId,
            startedAt,
            completedAt,
            snapshot.AccountsChecked,
            snapshot.WalletsChecked,
            snapshot.InvoicesChecked,
            snapshot.Issues
                .Select(x => (x.Scope, x.ResourceId, x.CachedMinorUnits, x.LedgerMinorUnits, x.DifferenceMinorUnits))
                .ToList());

        if (created.IsFailure)
        {
            return Result.Failure<ReconciliationRunResponse>(created.Error);
        }

        runs.Add(created.Value);
        Result save = await unitOfWork.SaveAsync(
            ReconciliationErrors.WriteConflict,
            ReconciliationErrors.WriteConflict,
            cancellationToken);
        if (save.IsFailure)
        {
            return Result.Failure<ReconciliationRunResponse>(save.Error);
        }

        ReconciliationRun run = created.Value;
        return new ReconciliationRunResponse(
            run.Id,
            run.StartedBy,
            run.StartedAtUtc,
            run.CompletedAtUtc,
            run.AccountsChecked,
            run.WalletsChecked,
            run.InvoicesChecked,
            run.IssueCount);
    }
}
