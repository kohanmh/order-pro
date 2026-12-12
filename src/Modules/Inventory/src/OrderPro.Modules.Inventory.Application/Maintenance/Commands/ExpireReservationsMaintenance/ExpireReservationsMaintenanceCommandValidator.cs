namespace OrderPro.Modules.Inventory.Application.Maintenance.Commands.ExpireReservationsMaintenance;

internal sealed class ExpireReservationsMaintenanceCommandValidator
    : AbstractValidator<ExpireReservationsMaintenanceCommand>
{
    public ExpireReservationsMaintenanceCommandValidator()
    {
        RuleFor(x => x.Limit).GreaterThan(0).When(x => x.Limit.HasValue);
    }
}
