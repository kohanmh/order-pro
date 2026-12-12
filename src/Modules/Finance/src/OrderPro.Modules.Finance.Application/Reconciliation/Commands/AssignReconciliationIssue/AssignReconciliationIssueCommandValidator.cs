namespace OrderPro.Modules.Finance.Application.Reconciliation.Commands.AssignReconciliationIssue;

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
