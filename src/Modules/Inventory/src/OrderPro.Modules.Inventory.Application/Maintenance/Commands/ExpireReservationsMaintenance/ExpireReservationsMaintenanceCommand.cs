namespace OrderPro.Modules.Inventory.Application.Maintenance.Commands.ExpireReservationsMaintenance;

public sealed record ExpireReservationsMaintenanceCommand(bool Apply, int? Limit)
    : ICommand<MaintenanceCountResponse>;
