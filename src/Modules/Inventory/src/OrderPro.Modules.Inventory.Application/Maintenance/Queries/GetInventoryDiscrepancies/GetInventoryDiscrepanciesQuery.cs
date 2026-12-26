namespace OrderPro.Modules.Inventory.Application.Maintenance.Queries.GetInventoryDiscrepancies;

public sealed record GetInventoryDiscrepanciesQuery(string SearchTerm = "") : IQuery<IReadOnlyList<InventoryDiscrepancyResponse>>;
