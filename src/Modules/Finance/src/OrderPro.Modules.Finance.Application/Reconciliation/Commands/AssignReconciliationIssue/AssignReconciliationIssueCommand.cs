using OrderPro.Modules.Finance.Domain.ReconciliationRuns;
using OrderPro.Modules.Finance.Domain.ReconciliationRuns.ReconciliationIssues;
using FluentValidation;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Finance.Application.Abstractions.Concurrency;
using OrderPro.Modules.Finance.Application.Abstractions.Data;
using OrderPro.Modules.Finance.Application.Reconciliation.Queries.GetReconciliationRun;

namespace OrderPro.Modules.Finance.Application.Reconciliation.Commands.AssignReconciliationIssue;

public sealed record AssignReconciliationIssueCommand(
    Guid IssueId,
    Guid AssigneeId,
    string RowVersion) : ICommand<ReconciliationIssueDetailResponse>;

internal sealed class AssignReconciliationIssueCommandValidator
    : AbstractValidator<AssignReconciliationIssueCommand>
{
    public AssignReconciliationIssueCommandValidator()
    {
        RuleFor(x => x.IssueId).NotEmpty();
        RuleFor(x => x.AssigneeId).NotEmpty();
        RuleFor(x => x.RowVersion).NotEmpty();
    }
}

internal sealed class AssignReconciliationIssueCommandHandler(
    IReconciliationRunRepository runs,
    IUnitOfWork unitOfWork)
    : ICommandHandler<AssignReconciliationIssueCommand, ReconciliationIssueDetailResponse>
{
    public async Task<Result<ReconciliationIssueDetailResponse>> Handle(
        AssignReconciliationIssueCommand request,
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
        Result assigned = run.AssignIssue(request.IssueId, request.AssigneeId);
        if (assigned.IsFailure)
        {
            return Result.Failure<ReconciliationIssueDetailResponse>(assigned.Error);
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
