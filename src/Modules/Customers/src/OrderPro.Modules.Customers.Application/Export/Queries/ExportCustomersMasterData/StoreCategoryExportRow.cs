namespace OrderPro.Modules.Customers.Application.Export.Queries.ExportCustomersMasterData;

internal sealed record StoreCategoryExportRow(string Name, decimal DiscountPercent, bool IsDefault, int SortOrder);
