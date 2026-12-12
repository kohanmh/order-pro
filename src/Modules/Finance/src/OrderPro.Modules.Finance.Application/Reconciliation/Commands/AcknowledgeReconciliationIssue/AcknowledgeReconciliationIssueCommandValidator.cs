namespace OrderPro.Modules.Finance.Application.Reconciliation.Commands.AcknowledgeReconciliationIssue;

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
