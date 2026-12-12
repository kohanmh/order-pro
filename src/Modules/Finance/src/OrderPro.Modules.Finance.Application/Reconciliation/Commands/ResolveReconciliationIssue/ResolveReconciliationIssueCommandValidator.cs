namespace OrderPro.Modules.Finance.Application.Reconciliation.Commands.ResolveReconciliationIssue;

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
