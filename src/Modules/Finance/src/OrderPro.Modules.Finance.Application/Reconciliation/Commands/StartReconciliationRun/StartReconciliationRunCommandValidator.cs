namespace OrderPro.Modules.Finance.Application.Reconciliation.Commands.StartReconciliationRun;

internal sealed class StartReconciliationRunCommandValidator : AbstractValidator<StartReconciliationRunCommand>
{
    public StartReconciliationRunCommandValidator()
    {
        RuleFor(x => x.ActorId).NotEmpty();
    }
}
