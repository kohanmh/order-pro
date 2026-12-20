namespace OrderPro.Modules.Customers.Application.Export.Queries.ExportCustomersMasterData;

internal sealed record CityExportRow(string Code, string Name, string ProvinceCode, bool IsActive);
