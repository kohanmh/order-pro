namespace OrderPro.Modules.Customers.Application.Export.Queries.ExportCustomersMasterData;

internal sealed record CityExportRow(int Id, string Name, string ProvinceCode, bool IsActive);
