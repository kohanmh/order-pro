using OrderPro.Modules.Finance.Domain.ReconciliationRuns;
using OrderPro.Modules.Finance.Domain.ReconciliationRuns.ReconciliationIssues;
using FluentValidation;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Finance.Application.Abstractions.Concurrency;
using OrderPro.Modules.Finance.Application.Abstractions.Data;
using OrderPro.Modules.Finance.Application.Reconciliation.Queries.GetReconciliationRun;

namespace OrderPro.Modules.Finance.Application.Reconciliation.Commands.ResolveReconciliationIssue;

public sealed record ResolveReconciliationIssueCommand(
    Guid IssueId,
    Guid ActorId,
    string Note,
    string RowVersion) : ICommand<ReconciliationIssueDetailResponse>;

internal sealed class ResolveReconciliationIssueCommandValidator
    : AbstractValidator<ResolveReconciliationIssueCommand>
{
    public ResolveReconciliationIssueCommandValidator()
    {
        RuleFor(x => x.IssueId).NotEmpty();
        RuleFor(x => x.ActorId).NotEmpty();
        RuleFor(x => x.Note).NotEmpty().MaximumLength(2000);
        RuleFor(x => x.RowVersion).NotEmpty();
    }
}

internal sealed class ResolveReconciliationIssueCommandHandler(
    IReconciliationRunRepository runs,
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
