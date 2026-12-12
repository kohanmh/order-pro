namespace OrderPro.Modules.Finance.Application.Reconciliation.Commands.StartReconciliationRun;

public sealed record StartReconciliationRunCommand(Guid ActorId) : ICommand<ReconciliationRunResponse>;
