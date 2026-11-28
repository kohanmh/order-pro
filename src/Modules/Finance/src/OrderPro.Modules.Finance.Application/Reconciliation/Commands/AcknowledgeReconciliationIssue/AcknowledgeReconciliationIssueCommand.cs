using OrderPro.Modules.Finance.Domain.ReconciliationRuns;
using OrderPro.Modules.Finance.Domain.ReconciliationRuns.ReconciliationIssues;
using FluentValidation;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Finance.Application.Abstractions.Concurrency;
using OrderPro.Modules.Finance.Application.Abstractions.Data;
using OrderPro.Modules.Finance.Application.Reconciliation.Queries.GetReconciliationRun;

namespace OrderPro.Modules.Finance.Application.Reconciliation.Commands.AcknowledgeReconciliationIssue;

public sealed record AcknowledgeReconciliationIssueCommand(
    Guid IssueId,
    Guid ActorId,
    string? Note,
    string RowVersion) : ICommand<ReconciliationIssueDetailResponse>;

internal sealed class AcknowledgeReconciliationIssueCommandValidator
    : AbstractValidator<AcknowledgeReconciliationIssueCommand>
{
    public AcknowledgeReconciliationIssueCommandValidator()
    {
        RuleFor(x => x.IssueId).NotEmpty();
        RuleFor(x => x.ActorId).NotEmpty();
        RuleFor(x => x.RowVersion).NotEmpty();
        RuleFor(x => x.Note).MaximumLength(2000);
    }
}

internal sealed class AcknowledgeReconciliationIssueCommandHandler(
    IReconciliationRunRepository runs,
    IDateTimeProvider clock,
    IUnitOfWork unitOfWork)
    : ICommandHandler<AcknowledgeReconciliationIssueCommand, ReconciliationIssueDetailResponse>
{
    public async Task<Result<ReconciliationIssueDetailResponse>> Handle(
        AcknowledgeReconciliationIssueCommand request,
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
        Result acknowledged = run.AcknowledgeIssue(request.IssueId, request.ActorId, request.Note, clock.UtcNow);
        if (acknowledged.IsFailure)
        {
            return Result.Failure<ReconciliationIssueDetailResponse>(acknowledged.Error);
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
