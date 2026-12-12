namespace OrderPro.Modules.Inventory.Application.Maintenance.Queries.GetInventoryDiscrepancies;

public sealed record GetInventoryDiscrepanciesQuery() : IQuery<IReadOnlyList<InventoryDiscrepancyResponse>>;
