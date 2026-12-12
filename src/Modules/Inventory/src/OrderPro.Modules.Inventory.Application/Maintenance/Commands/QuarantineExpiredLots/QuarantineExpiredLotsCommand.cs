namespace OrderPro.Modules.Inventory.Application.Maintenance.Commands.QuarantineExpiredLots;

public sealed record QuarantineExpiredLotsCommand(bool Apply, int? Limit)
    : ICommand<MaintenanceCountResponse>;
