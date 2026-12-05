using OrderPro.Modules.Finance.Domain.ReconciliationRuns;
using System.Data.Common;
using FluentValidation;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Finance.Application.Abstractions.Data;

namespace OrderPro.Modules.Finance.Application.Reconciliation.Commands.StartReconciliationRun;

public sealed record StartReconciliationRunCommand(Guid ActorId) : ICommand<ReconciliationRunResponse>;

public sealed record ReconciliationRunResponse(
    Guid Id,
    Guid StartedBy,
    DateTime StartedAtUtc,
    DateTime CompletedAtUtc,
    int AccountsChecked,
    int WalletsChecked,
    int InvoicesChecked,
    int IssueCount);

internal sealed class StartReconciliationRunCommandValidator : AbstractValidator<StartReconciliationRunCommand>
{
    public StartReconciliationRunCommandValidator()
    {
        RuleFor(x => x.ActorId).NotEmpty();
    }
}

internal sealed class StartReconciliationRunCommandHandler(
    IDbConnectionFactory dbConnectionFactory,
    IReconciliationRunRepository runs,
    IDateTimeProvider clock,
    IUnitOfWork unitOfWork) : ICommandHandler<StartReconciliationRunCommand, ReconciliationRunResponse>
{
    public async Task<Result<ReconciliationRunResponse>> Handle(
        StartReconciliationRunCommand request,
        CancellationToken cancellationToken)
    {
        DateTime startedAt = clock.UtcNow;
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
        FinanceReconciliationScanner.Snapshot snapshot =
            await FinanceReconciliationScanner.ScanAsync(connection, cancellationToken);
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

        runs.Insert(created.Value);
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
