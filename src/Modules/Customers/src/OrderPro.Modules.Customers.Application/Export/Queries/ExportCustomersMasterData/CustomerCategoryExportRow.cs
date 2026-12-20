namespace OrderPro.Modules.Customers.Application.Export.Queries.ExportCustomersMasterData;

internal sealed record CustomerCategoryExportRow(string Slug, string Name, string? Color, int SortOrder, bool IsActive);
